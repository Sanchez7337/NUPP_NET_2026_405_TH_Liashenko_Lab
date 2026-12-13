using Library.Common.Data;
using Library.Common.Sync;
using Library.Infrastructure;
using Library.Infrastructure.Models;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Library.ConsoleApp;

/// <summary>
/// Демонстрація lab3: Entity Framework Core + SQLite, шаблон Репозиторій
/// і CRUD-сервіс, який працює вже не в пам'яті, а з базою даних.
/// </summary>
public static class DbLabRunner
{
    private const int BookCount = 1000;
    private const int MagazineCount = 350;
    private const int AuthorCount = 250;
    private const int ReaderCount = 250;
    private const int BorrowCount = 600;

    public static async Task RunAsync(bool reseed)
    {
        Section("Підключення до бази даних (Entity Framework Core + SQLite)");

        LibraryDatabase.EnsureFolder(LibraryDatabase.DatabaseFile);

        await using var context = LibraryContext.Create();

        Console.WriteLine($"Провайдер: {context.Database.ProviderName}");
        Console.WriteLine($"ConnectionString: Data Source={LibraryDatabase.DatabaseFile}");
        Console.WriteLine($"Файл БД: {(File.Exists(LibraryDatabase.DatabaseFile) ? "існує" : "ще немає")}, {DescribeSize(LibraryDatabase.DatabaseFile)}");

        if (reseed)
        {
            await context.Database.EnsureDeletedAsync();
            Console.WriteLine("EnsureDeletedAsync: дані та схема видалені (режим --reseed).");
            await context.Database.MigrateAsync();
            Console.WriteLine("MigrateAsync: схему відтворено з міграції.");
        }

        var applied = await context.Database.GetAppliedMigrationsAsync();
        var pending = await context.Database.GetPendingMigrationsAsync();

        Console.WriteLine($"Застосовані міграції: {(applied.Any() ? string.Join(", ", applied) : "немає")}");
        Console.WriteLine($"Очікують застосування: {(pending.Any() ? string.Join(", ", pending) : "немає")}");

        await context.Database.MigrateAsync();
        Console.WriteLine("MigrateAsync: схема актуальна.");

        ShowSchema(context);
        await RepositoryWalkthroughAsync();
        await ServiceWalkthroughAsync();
        await SeedAsync(context);
        await LinqReportsAsync(context);
        RelationsDemo(context);
        await PaginationWithSqlAsync();
        await ConcurrencyDemoAsync(context);
        IntegrityDemo();
        Checkpoint();

        Console.WriteLine();
        Console.WriteLine($"Файл БД після запуску: {DescribeSize(LibraryDatabase.DatabaseFile)}");
    }

    // SQLite тримає зміни у -wal журналі; для коміту в гіт потрібен самодостатній файл бази
    private static void Checkpoint()
    {
        using var connection = new SqliteConnection($"Data Source={LibraryDatabase.DatabaseFile}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE); PRAGMA journal_mode=DELETE;";
        command.ExecuteScalar();

        var wal = Path.ChangeExtension(LibraryDatabase.DatabaseFile, ".db-wal");

        Console.WriteLine($"Журнал WAL злито в основний файл (лишок: {(File.Exists(wal) ? DescribeSize(wal) : "немає")}).");
    }

    private static void ShowSchema(LibraryContext context)
    {
        Section("Створені таблиці та кількість рядків");

        using var connection = new SqliteConnection($"Data Source={LibraryDatabase.DatabaseFile}");
        connection.Open();

        Console.WriteLine("Таблиця              стовпців   рядків");

        foreach (var table in ReadTableNames(connection))
        {
            Console.WriteLine($"{table,-20} {ColumnCount(connection, table),8} {RowCount(connection, table),9:N0}");
        }

        Console.WriteLine($"Сутностей у моделі EF: {context.Model.GetEntityTypes().Count()}: " +
            string.Join(", ", context.Model.GetEntityTypes().Select(entity => entity.ShortName()).OrderBy(name => name)));
    }

    private static IEnumerable<string> ReadTableNames(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE '__EF%' AND name NOT LIKE 'sqlite_%' ORDER BY name;";

        using var reader = command.ExecuteReader();

        var names = new List<string>();

        while (reader.Read())
        {
            names.Add(reader.GetString(0));
        }

        return names;
    }

    private static int ColumnCount(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}');";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static long RowCount(SqliteConnection connection, string table)
    {
        // назви таблиць приходять із sqlite_master і додатково перевіряються, щоб у SQL не потрапив сторонній текст
        if (!IsSafeIdentifier(table))
        {
            return -1;
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{table}\";";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static bool IsSafeIdentifier(string value)
    {
        return value.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
    }

    // Пункт 3 методички: п'ять методів репозиторію напряму над DbContext
    private static async Task RepositoryWalkthroughAsync()
    {
        Section("Репозиторій: IRepository<BookModel> без сервісу");

        await using var context = LibraryContext.Create();
        var repository = new Repository<BookModel>(context);

        var fresh = BookModel.CreateNew();
        await repository.AddAsync(fresh);
        await context.SaveChangesAsync();

        Console.WriteLine($"AddAsync + SaveChanges: рядок отримав Id = {fresh.Id} (ключ видано базою, автоінкремент).");
        Console.WriteLine($"GetByIdAsync({fresh.Id}): {fresh.Title} ({fresh.PublicationYear}), ISBN {fresh.Isbn}");
        Console.WriteLine($"GetAllAsync(): записів у вибірці — {(await repository.GetAllAsync()).Count()}");

        fresh.PageCount += 50;
        await repository.Update(fresh);
        await context.SaveChangesAsync();
        Console.WriteLine($"Update: сторінок тепер {fresh.PageCount} (оновлено рядок {fresh.Id}).");

        Console.WriteLine($"ExistsAsync({fresh.Id}): {await repository.ExistsAsync(fresh.Id)}, " +
            $"ExistsAsync(999999): {await repository.ExistsAsync(999999)}");

        await repository.Delete(fresh);
        await context.SaveChangesAsync();
        Console.WriteLine($"Delete + SaveChanges: лишилось {await repository.CountAsync()} рядків.");
    }

    // Пункт 4 методички: оновлений асинхронний CRUD-сервіс поверх репозиторію
    private static async Task ServiceWalkthroughAsync()
    {
        Section("CRUD-сервіс поверх репозиторію: повний цикл");

        await using var context = LibraryContext.Create();
        await using var service = new EfCrudServiceAsync<AuthorModel>(new Repository<AuthorModel>(context));

        Console.WriteLine($"Сховище сервісу: {service.StorageDescription}");

        var first = WithProfile(AuthorModel.CreateNew());
        var second = WithProfile(AuthorModel.CreateNew());

        Console.WriteLine($"CreateAsync (перший): {await service.CreateAsync(first)}");
        Console.WriteLine($"CreateAsync (той самий Guid вдруге): {await service.CreateAsync(first)}");
        Console.WriteLine($"CreateAsync (другий): {await service.CreateAsync(second)}");
        Console.WriteLine($"SaveAsync: {await service.SaveAsync()}, рядків записано: {service.RowsWritten}");

        var restored = await service.ReadAsync(first.PublicId);
        Console.WriteLine($"ReadAsync за Guid: {restored?.FullName} ({restored?.BirthYear}), країна {restored?.Country}, Id у БД: {restored?.Id}");
        Console.WriteLine($"ReadAsync за невідомим Guid: {(((await service.ReadAsync(Guid.NewGuid()))) is null ? "null" : "неочікувано")}");

        restored!.BirthYear = 1901;
        Console.WriteLine($"UpdateAsync: {await service.UpdateAsync(restored)}, SaveAsync: {await service.SaveAsync()}");
        Console.WriteLine($"Рік народження після оновлення: {(await service.ReadAsync(first.PublicId))?.BirthYear}");

        Console.WriteLine($"UpdateAsync для елемента, якого немає в БД: {await service.UpdateAsync(WithProfile(AuthorModel.CreateNew()))}");
        Console.WriteLine($"RemoveAsync: {await service.RemoveAsync(second)}, SaveAsync: {await service.SaveAsync()}");
        Console.WriteLine($"Автори у таблиці: {service.Count}, лічильник операцій сервісу: {service.Operations}");

        Console.WriteLine("Сервіс реалізує IEnumerable<T> — перебираємо Authors напряму (перші 3):");

        foreach (var author in service.Take(3))
        {
            Console.WriteLine($"  - {author.FullName}, {author.Country}");
        }

        Console.WriteLine($"Останнє збереження: {service.LastSavedAt:HH:mm:ss.fff}, помилка: {service.LastSaveError ?? "немає"}");
    }

    private static AuthorModel WithProfile(AuthorModel author)
    {
        author.Profile = new AuthorProfileModel
        {
            Bio = AuthorProfileModel.BioFor(author.FullName),
            Email = RandomData.EmailFor(author.FullName),
            BooksInPrint = (short)RandomData.Int(0, 40)
        };

        return author;
    }

    private static async Task SeedAsync(LibraryContext context)
    {
        Section($"Паралельне наповнення БД: {BookCount + MagazineCount + AuthorCount + ReaderCount + BorrowCount} об'єктів");

        Console.WriteLine($"Ядер CPU: {Environment.ProcessorCount}; створюємо через Parallell.CreateManyAsync + CreateNew()");

        if (await context.Books.AnyAsync())
        {
            Console.WriteLine("Книги вже є в базі — генерацію пропускаю (запусти з --reseed, щоб перестворити дані).");
            return;
        }

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        await using var categories = new EfCrudServiceAsync<CategoryModel>(new Repository<CategoryModel>(context));

        foreach (var name in CategoryModel.KnownNames)
        {
            await categories.CreateAsync(new CategoryModel { Name = name });
        }

        await categories.SaveAsync();

        await using var authors = new EfCrudServiceAsync<AuthorModel>(new Repository<AuthorModel>(context));
        var createdAuthors = await Parallell.CreateManyAsync(authors, AuthorCount, () => WithProfile(AuthorModel.CreateNew()));
        await authors.SaveAsync();

        var authorIds = (await authors.ReadAllAsync()).Select(author => author.Id).ToArray();

        await using var books = new EfCrudServiceAsync<BookModel>(new Repository<BookModel>(context));
        var createdBooks = await Parallell.CreateManyAsync(books, BookCount, () =>
        {
            var book = BookModel.CreateNew();
            book.AuthorId = authorIds[RandomData.Int(0, authorIds.Length - 1)];
            return book;
        });

        await books.SaveAsync();

        await using var readers = new EfCrudServiceAsync<ReaderModel>(new Repository<ReaderModel>(context));
        var createdReaders = await Parallell.CreateManyAsync(readers, ReaderCount);
        await readers.SaveAsync();

        // беруться саме відстежувані контекстом екземпляри: інакше EF сприйме їх як нові рядки
        var categorySnapshot = context.Categories.ToList();

        await using var magazines = new EfCrudServiceAsync<MagazineModel>(new Repository<MagazineModel>(context));
        var createdMagazines = await Parallell.CreateManyAsync(magazines, MagazineCount, () =>
        {
            var magazine = MagazineModel.CreateNew();

            // багато-до-багатьох: до кожного випуску прив'язуємо 1-3 категорії
            magazine.Categories = Enumerable.Range(0, RandomData.Int(1, 3))
                .Select(_ => categorySnapshot[RandomData.Int(0, categorySnapshot.Count - 1)])
                .Distinct()
                .ToList();

            return magazine;
        });

        await magazines.SaveAsync();

        var bookIds = (await books.ReadAllAsync()).Select(book => book.Id).ToArray();
        var readerIds = (await readers.ReadAllAsync()).Select(reader => reader.Id).ToArray();

        await using var borrows = new EfCrudServiceAsync<BorrowRecordModel>(new Repository<BorrowRecordModel>(context));
        var used = new HashSet<(int, int)>();

        for (var i = 0; i < BorrowCount; i++)
        {
            var readerId = readerIds[i % readerIds.Length];
            var bookId = bookIds[(i * 37 + i / readerIds.Length) % bookIds.Length];

            if (!used.Add((readerId, bookId)))
            {
                continue;
            }

            var borrowedAt = BorrowRecordModel.RandomBorrowDate();

            await borrows.CreateAsync(new BorrowRecordModel
            {
                ReaderId = readerId,
                BookId = bookId,
                BorrowedAt = borrowedAt,
                ReturnedAt = RandomData.Chance(0.55) ? borrowedAt.AddDays(RandomData.Int(1, 40)) : null
            });
        }

        await borrows.SaveAsync();

        stopwatch.Stop();

        context.ChangeTracker.Clear();

        Console.WriteLine($"Створено: автори {createdAuthors}, книги {createdBooks}, журнали {createdMagazines}, " +
            $"читачі {createdReaders}, видач {used.Count} — усе за {stopwatch.ElapsedMilliseconds} мс");
        Console.WriteLine($"Разом рядків у 8 таблицях: {RowTotal(context):N0}");
        Console.WriteLine($"Повторний CreateAsync вже наявним Guid: {await books.CreateAsync((await books.ReadAllAsync()).First())} (такий запис уже є в БД)");
    }

    private static async Task LinqReportsAsync(LibraryContext context)
    {
        Section("Книги: мінімум / максимум / середнє (LINQ над SQL)");

        Numbers("Рік видання", await context.Books.Select(book => book.PublicationYear).ToArrayAsync());
        Numbers("Кількість сторінок", await context.Books.Select(book => book.PageCount).ToArrayAsync());

        Console.WriteLine($"Агрегати рахує SQLite: років мін {await context.Books.MinAsync(b => b.PublicationYear)} / " +
            $"макс {await context.Books.MaxAsync(b => b.PublicationYear)}, сторінок мін {await context.Books.MinAsync(b => b.PageCount)} / " +
            $"макс {await context.Books.MaxAsync(b => b.PageCount)} / середнє {await context.Books.AverageAsync(b => b.PageCount):0.##} / " +
            $"сума {await context.Books.SumAsync(b => b.PageCount):N0}");

        Console.WriteLine("Where + Select (доступні видання до 2000 р.): " +
            string.Join(" | ", await context.Books.Where(b => b.PublicationYear < 2000 && b.IsAvailable)
                .OrderBy(b => b.Id).Take(3).Select(b => b.Title).ToListAsync()));

        Console.WriteLine("OrderByDescending + Take (найтовстіші): " +
            string.Join(" | ", await context.Books.OrderByDescending(b => b.PageCount).Take(3)
                .Select(b => $"{b.Title} ({b.PageCount})").ToListAsync()));

        Console.WriteLine("GroupBy (найпоширеніші десятиліття): " +
            string.Join(" | ", await context.Books
                .GroupBy(b => b.PublicationYear / 10 * 10)
                .Select(g => new { Decade = g.Key, Total = g.Count() })
                .OrderByDescending(g => g.Total).Take(3)
                .Select(g => $"{g.Decade} р. x{g.Total}").ToListAsync()));

        Console.WriteLine($"Унікальних ISBN: {await context.Books.Select(b => b.Isbn).Distinct().CountAsync()}, " +
            $"авторів із книгами: {await context.Books.Where(b => b.AuthorId != null).Select(b => b.AuthorId!.Value).Distinct().CountAsync()}");

        Console.WriteLine("SQL, який насправді пішов у базу:");
        PrintSql(query =>
        {
            _ = query.Books.Where(b => b.PageCount > 1000 && b.IsAvailable).Select(b => b.Title).ToList();
            _ = query.Books.Average(b => b.PageCount);
        });

        Section("Журнали / автори / читачі: агрегати");

        Numbers("Журнали: рік видання", await context.Magazines.Select(m => m.PublicationYear).ToArrayAsync());
        Numbers("Журнали: номер випуску", await context.Magazines.Select(m => m.IssueNumber).ToArrayAsync());
        Numbers("Автори: рік народження", await context.Authors.Select(a => a.BirthYear).ToArrayAsync());
        Numbers("Читачі: позичено книг", await context.Readers.Select(r => r.BorrowedBooksCount).ToArrayAsync());

        Console.WriteLine("GroupBy за категоріями: " +
            string.Join(" | ", await context.Categories
                .Select(c => new { c.Name, Total = c.Magazines.Count, Avg = c.Magazines.Average(m => m.IssueNumber) })
                .OrderByDescending(c => c.Total).Take(3)
                .Select(c => $"{c.Name}: {c.Total} (сер. № {c.Avg:0.#})").ToListAsync()));

        Console.WriteLine("Найчисленніші країни авторів: " +
            string.Join(" | ", await context.Authors
                .GroupBy(a => a.Country)
                .Select(g => new { Country = g.Key, Total = g.Count() })
                .OrderByDescending(g => g.Total).Take(3)
                .Select(g => $"{g.Country} x{g.Total}").ToListAsync()));

        Console.WriteLine($"Активних (>7 книг): {await context.Readers.CountAsync(r => r.BorrowedBooksCount > 7)}, " +
            $"ТОП-читач: {await context.Readers.OrderByDescending(r => r.BorrowedBooksCount)
                .Select(r => $"{r.FullName} — {r.BorrowedBooksCount} книг").FirstAsync()}");

        Section("Наслідування Table-per-Type: запит до базового DbSet");

        Console.WriteLine($"LibraryItems (книги + журнали): {await context.LibraryItems.CountAsync()}, з них книг " +
            $"{await context.LibraryItems.OfType<BookModel>().CountAsync()}, журналів {await context.LibraryItems.OfType<MagazineModel>().CountAsync()}");

        Console.WriteLine($"Середній рік видання по обох підтипах: {await context.LibraryItems.AverageAsync(i => i.PublicationYear):0.##} " +
            $"(SQLite з'єднує LibraryItems з Books та Magazines)");
    }

    private static void RelationsDemo(LibraryContext context)
    {
        Section("Зв'язки: один-до-одного, один-до-багатьох, багато-до-багатьох");

        var author = context.Authors
            .Include(a => a.Profile)
            .Include(a => a.Books)
            .OrderByDescending(a => a.Books.Count)
            .First();

        Console.WriteLine($"1:1  Authors #{author.Id} '{author.FullName}' -> AuthorProfiles #{author.Profile?.Id} " +
            $"(той самий Id: {author.Profile?.Id == author.Id}), email {author.Profile?.Email}");

        Console.WriteLine($"1:N  Author '{author.FullName}' має книг {author.Books.Count}, " +
            $"найстаріша {author.Books.Min(b => b.PublicationYear)} р., найновіша {author.Books.Max(b => b.PublicationYear)} р.");

        var borrow = context.BorrowRecords.Include(b => b.Reader).Include(b => b.Book).First();

        Console.WriteLine($"N:M  Readers '{borrow.Reader?.FullName}' <-> Books '{borrow.Book?.Title}' " +
            $"через таблицю-в'язку BorrowRecords (BorrowedAt {borrow.BorrowedAt:dd.MM.yyyy}, ReturnedAt " +
            $"{(borrow.ReturnedAt is null ? "не повернув" : borrow.ReturnedAt.Value.ToString("dd.MM.yyyy"))})");

        var magazine = context.Magazines.Include(m => m.Categories).First(m => m.Categories.Count > 1);

        Console.WriteLine($"N:M  Magazines '{magazine.Title}' <-> Categories: {string.Join(", ", magazine.Categories.Select(c => c.Name))} " +
            "через MagazineCategories (жодного класа-в'язки в коді)");

        Console.WriteLine($"Видано {context.BorrowRecords.LongCount()} записів; повернутих " +
            $"{context.BorrowRecords.Count(b => b.ReturnedAt != null)}, на руках " +
            $"{context.BorrowRecords.Count(b => b.ReturnedAt == null)}");

        Console.WriteLine("Як Include перетворюється на SQL:");

        PrintSql(context =>
        {
            _ = context.Authors.Include(a => a.Books).Where(a => a.Books.Count > 3).Take(2).ToList();
            _ = context.Readers.Include(r => r.Borrows).ThenInclude(b => b.Book).Take(2).ToList();
        });
    }

    private static async Task PaginationWithSqlAsync()
    {
        Section("Пагінація ReadAllAsync(page, amount): Skip/Take виконуються в SQL");

        var sql = new List<string>();

        await using var context = LibraryContext.Create(message => CollectSql(sql, message));

        await using var service = new EfCrudServiceAsync<BookModel>(new Repository<BookModel>(context));

        for (var page = 1; page <= 3; page++)
        {
            var items = await service.ReadAllAsync(page, 4);
            Console.WriteLine($"Сторінка {page}: {string.Join(" | ", items.Select(b => $"{b.Title} ({b.PublicationYear})"))}");
        }

        Console.WriteLine($"Сторінка за межами таблиці повертає {((ICollection<BookModel>)await service.ReadAllAsync(9999, 4)).Count} елементів.");

        try
        {
            await service.ReadAllAsync(0, 4);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Console.WriteLine($"Сторінка 0 => {exception.ParamName}: {exception.Message}");
        }

        foreach (var line in sql.Take(3))
        {
            Console.WriteLine($"  SQL: {line}");
        }
    }

    private static async Task ConcurrencyDemoAsync(LibraryContext context)
    {
        Section("Багатопотоковість: 8 потоків пишуть через один сервіс");

        await using var service = new EfCrudServiceAsync<ReaderModel>(new Repository<ReaderModel>(context));

        var before = service.Count;
        const int perThread = 25;

        var tasks = Enumerable.Range(0, 8).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < perThread; i++)
            {
                await service.CreateAsync(ReaderModel.CreateNew());
            }
        })).ToArray();

        await Task.WhenAll(tasks);

        var saved = await service.SaveAsync();
        var after = service.Count;

        Console.WriteLine($"Запустили {tasks.Length} потоків по {perThread} записів; SaveAsync: {saved}, " +
            $"до {before} -> після {after} (+{after - before}).");
        Console.WriteLine("DbContext не потокобезпечний, тому сервіс чергує звернення через SemaphoreSlim (успадок lab2).");

        var race = Parallell.RaceDemo(100_000);

        Console.WriteLine($"Перегони лічильника 100 000 інкрементів у 4 потоках: без захисту {race.WithoutLock:N0} | " +
            $"lock {race.WithLock:N0} | Interlocked {race.WithInterlocked:N0}");
    }

    private static void IntegrityDemo()
    {
        Section("Цілісність: зовнішні ключі та CHECK-обмеження");

        using (var context = LibraryContext.Create())
        {
            var author = context.Authors.Include(a => a.Books).Where(a => a.Books.Count > 0).OrderBy(a => a.Id).First();
            var owned = author.Books.Count;

            context.Authors.Remove(author);
            context.SaveChanges();

            var orphans = context.Books.Count(b => b.AuthorId == null);

            Console.WriteLine($"ON DELETE SET NULL: видалив автора #{author.Id} ('{author.FullName}'), " +
                $"його книг було {owned}; книг без автора в БД тепер {orphans}.");
        }

        using (var context = LibraryContext.Create())
        {
            var reader = context.Readers.Include(r => r.Borrows).Where(r => r.Borrows.Count > 0).OrderBy(r => r.Id).First();
            var readerId = reader.Id;
            var records = reader.Borrows.Count;

            context.Readers.Remove(reader);
            context.SaveChanges();

            Console.WriteLine($"ON DELETE CASCADE: видалив читача #{readerId}; у нього було {records} видач, " +
                $"рядків з таким ReaderId після видалення: {context.BorrowRecords.Count(b => b.ReaderId == readerId)}.");
        }

        using (var context = LibraryContext.Create())
        {
            var broken = BookModel.CreateNew();
            broken.PageCount = 50_000;

            try
            {
                context.Books.Add(broken);
                context.SaveChanges();
                Console.WriteLine("CHECK CK_Books_PageCount не спрацювало — дивна поведінка провайдера.");
            }
            catch (DbUpdateException exception)
            {
                Console.WriteLine($"CHECK CK_Books_PageCount відхилив запис із {broken.PageCount} сторінок: {RootMessage(exception)}");
            }
        }

        using var connection = new SqliteConnection($"Data Source={LibraryDatabase.DatabaseFile}");
        connection.Open();

        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys;";
        Console.WriteLine($"PRAGMA foreign_keys = {Convert.ToInt64(pragma.ExecuteScalar())} (SQLite перевіряє FK лише коли він увімкнений)");
    }

    private static string RootMessage(Exception exception)
    {
        var current = exception;

        while (current.InnerException is not null)
        {
            current = current.InnerException;
        }

        var firstLine = current.Message.Split('\n')[0].Trim();
        return firstLine.Length > 150 ? firstLine[..150] + "..." : firstLine;
    }

    // EF Core логує команду багатьма рядками з префіксом "info:" — залишаю лише текст SQL
    private static void CollectSql(List<string> target, string message)
    {
        var lines = message.Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        var commandLine = lines.FindIndex(line => line.StartsWith("Execut", StringComparison.Ordinal));

        if (commandLine < 0 || commandLine == lines.Count - 1)
        {
            return;
        }

        var sql = string.Join(' ', lines.Skip(commandLine + 1));

        if (!sql.StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
            && !sql.StartsWith("INSERT", StringComparison.OrdinalIgnoreCase)
            && !sql.StartsWith("UPDATE", StringComparison.OrdinalIgnoreCase)
            && !sql.StartsWith("DELETE", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lock (target)
        {
            target.Add(sql.Length > 210 ? sql[..210] + "..." : sql);
        }
    }

    private static void PrintSql(Action<LibraryContext> action)
    {
        var lines = new List<string>();

        using var context = LibraryContext.Create(message => CollectSql(lines, message));

        action(context);

        foreach (var line in lines.Take(2))
        {
            Console.WriteLine($"  {line}");
        }
    }

    private static long RowTotal(LibraryContext context)
    {
        return context.Books.LongCount() + context.Magazines.LongCount()
            + context.Authors.LongCount() + context.AuthorProfiles.LongCount() + context.Readers.LongCount()
            + context.BorrowRecords.LongCount() + context.Categories.LongCount();
    }

    private static string DescribeSize(string file)
    {
        if (!File.Exists(file))
        {
            return "0 КБ";
        }

        return $"{new FileInfo(file).Length / 1024.0:0.#} КБ";
    }

    private static void Section(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"===== {title} =====");
    }

    private static void Numbers(string label, int[] values)
    {
        if (values.Length == 0)
        {
            Console.WriteLine($"{label,-24} порожня вибірка");
            return;
        }

        Console.WriteLine($"{label,-24} мін {values.Min(),7} | макс {values.Max(),7} | " +
            $"середнє {values.Average(),9:0.00} | сума {values.Sum(),12:N0}");
    }
}
