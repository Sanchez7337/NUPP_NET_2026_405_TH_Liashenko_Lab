using System.Diagnostics;
using Library.Common.Sync;
using Library.Nosql;
using Library.Nosql.Documents;
using Library.Nosql.Repositories;
using LiteDB;

namespace Library.ConsoleApp;

/// <summary>Додаткове завдання lab3: той самий репозиторій, але поверх документної бази LiteDB.</summary>
public static class NosqlLabRunner
{
    private const int BookDocs = 1200;
    private const int ReaderDocs = 400;

    public static async Task RunAsync(bool reseed)
    {
        Section("Додаткове завдання: Library.Nosql на LiteDB (документна база без сервера)");

        using var library = new NoSqlLibrary();

        if (reseed)
        {
            library.Database.DropCollection(NoSqlStore.Collections.Books);
            library.Database.DropCollection(NoSqlStore.Collections.Readers);
            Console.WriteLine("DropCollection: колекції очищено (режим --reseed).");
        }

        Console.WriteLine($"Файл бази: {NoSqlStore.DatabaseFile}");
        Console.WriteLine($"Колекції до запуску: {(library.CollectionNames.Any() ? string.Join(", ", library.CollectionNames) : "ще немає")}");

        library.Books.EnsureIndex(document => document.PublicId, "idx_books_public_id", unique: true);
        library.Books.EnsureIndex(document => document.PublicationYear, "idx_books_year");
        library.Readers.EnsureIndex(document => document.Email, "idx_readers_email");

        var books = Fill(library.Books, BookDocs, BookDocument.CreateNew);
        var readers = Fill(library.Readers, ReaderDocs, ReaderDocument.CreateNew);

        library.Database.Checkpoint();

        Console.WriteLine($"books: {books.Created} документів згенеровано у 8 потоків за {books.GenerateMs} мс, " +
            $"вставлено пакетом за {books.InsertMs} мс (один Commit)");
        Console.WriteLine($"readers: {readers.Created} документів за {readers.GenerateMs} мс + {readers.InsertMs} мс на запис");

        var concurrent = await ParallelWritesAsync(library.Books, 8, 10, BookDocument.CreateNew);
        Console.WriteLine($"Окремо: конкурентний AddAsync із 8 потоків по 10 документів без транзакції — додано {concurrent} " +
            "(доступ до LiteDatabase під lock)");

        Console.WriteLine($"Після запису: books {await library.Books.CountAsync()}, readers {await library.Readers.CountAsync()}, " +
            $"файл {Size()}");

        Console.WriteLine($"Колекції у файлі: {string.Join(", ", library.CollectionNames)}");

        Section("Документ книги таким, яким він лежить у базі (JSON)");

        var firstBook = library.Books.ListAll().First();
        Console.WriteLine(Json(library, firstBook.Id, NoSqlStore.Collections.Books));

        Section("Запити до документної бази");

        var byId = await library.Books.GetByIdAsync(firstBook.Id);
        Console.WriteLine($"GetByIdAsync({firstBook.Id}): {byId?.Title}, автор {byId?.Author.FullName} ({byId?.Author.Country}) — без JOIN");
        Console.WriteLine($"FindByPublicIdAsync: {(await library.Books.FindByPublicIdAsync(firstBook.PublicId))?.Title}");

        var thick = library.Books.Where(document => document.PageCount > 1200);
        Console.WriteLine($"Where(PageCount > 1200): {thick.Count} документів, найтовстіший {thick.Max(document => document.PageCount)} сторінок");

        var years = library.Books.ListAll().Select(document => document.PublicationYear).ToArray();
        Console.WriteLine($"Мін/макс/середнє рік видання: {years.Min()} | {years.Max()} | {years.Average():0.##}");

        var page = library.Books.Page(2, 3);
        Console.WriteLine($"Сторінка 2 по 3: {string.Join(" | ", page.Select(document => $"{document.Id}: {document.Title}"))}");

        var tagged = library.Books.Where(document => document.Tags.Contains("featured"));
        Console.WriteLine($"Where(Tags містить 'featured'): {tagged.Count} документів (масив-поле, індекс не потрібен)");

        var active = library.Readers.ListAll().Where(document => document.History.Count >= 3).ToList();
        Console.WriteLine($"Читачів з >=3 позицій в історії: {active.Count}");

        var sample = active.FirstOrDefault();

        if (sample is not null)
        {
            Console.WriteLine($"Вкладена історія читача '{sample.FullName}' (масив у документі, не таблиця-в'язка):");

            foreach (var entry in sample.History)
            {
                Console.WriteLine($"  - {entry.Title}: взято {entry.BorrowedAt:dd.MM.yyyy}, " +
                    $"{(entry.ReturnedAt is null ? "на руках" : $"повернуто {entry.ReturnedAt.Value:dd.MM.yyyy}")}");
            }
        }

        Section("Оновлення та видалення документа");

        var target = library.Books.ListAll().First(document => document.IsAvailable);
        target.IsAvailable = false;
        target.Tags.Add("checked-out");
        await library.Books.Update(target);

        var reloaded = await library.Books.GetByIdAsync(target.Id);
        Console.WriteLine($"Update: доступна {reloaded?.IsAvailable}, теги: {string.Join(", ", reloaded?.Tags ?? [])}");

        var doomed = library.Books.ListAll().Last();
        await library.Books.Delete(doomed);

        Console.WriteLine($"Delete документа #{doomed.Id}: лишилось {await library.Books.CountAsync()}");
        Console.WriteLine($"Розмір файла після операцій: {Size()}");

        Console.WriteLine();
        Console.WriteLine("Порівняно з SQLite: замість 8 таблиць і зовнішніх ключів — 2 колекції, " +
            "де автор і історія видач лежать всередині документа.");
    }

    /// <summary>Лише документи books — для скріншотів нереляційної бази.</summary>
    public static void RunDocs()
    {
        Section("Library.Nosql: колекція books у LiteDB (документна база без сервера)");

        using var library = new NoSqlLibrary();

        Console.WriteLine($"Файл бази: {NoSqlStore.DatabaseFile}");
        Console.WriteLine($"Розмір файла: {Size()}");
        Console.WriteLine($"Колекції: {string.Join(", ", library.CollectionNames)}");
        Console.WriteLine($"Документів у books: {library.Books.ListAll().Count()}");

        Console.WriteLine();
        Console.WriteLine("--- перший документ колекції books повністю (автор вкладений, не JOIN) ---");
        Console.WriteLine(Json(library, library.Books.ListAll().First().Id, NoSqlStore.Collections.Books));

        Console.WriteLine();
        Console.WriteLine("--- ще 3 документи books (рядок = документ) ---");

        foreach (var book in library.Books.ListAll().Skip(1).Take(3))
        {
            Console.WriteLine(Json(library, book.Id, NoSqlStore.Collections.Books, indent: false));
        }
    }

    /// <summary>Один документ readers повністю — для скріншота вкладеної історії видач.</summary>
    public static void RunReaderDocs()
    {
        Section("Library.Nosql: колекція readers — історія видач вкладена в документ");

        using var library = new NoSqlLibrary();

        Console.WriteLine($"Файл бази: {NoSqlStore.DatabaseFile}");
        Console.WriteLine($"Документів у readers: {library.Readers.ListAll().Count()}");
        Console.WriteLine($"Читачів з >=3 позицій в історії: {library.Readers.ListAll().Count(document => document.History.Count >= 3)}");

        var sample = library.Readers.ListAll().OrderBy(document => document.History.Count).First();

        Console.WriteLine();
        Console.WriteLine("--- документ readers повністю (масив History всередині) ---");
        Console.WriteLine(Json(library, sample.Id, NoSqlStore.Collections.Readers));
    }

    /// <summary>Кілька документів readers по одному рядку — видно, що історія не в окремій таблиці.</summary>
    public static void RunReaderLines()
    {
        Section("Library.Nosql: документи readers — рядок = документ");

        using var library = new NoSqlLibrary();

        foreach (var reader in library.Readers.ListAll().Where(document => document.History.Count >= 2).Take(3))
        {
            Console.WriteLine(Json(library, reader.Id, NoSqlStore.Collections.Readers, indent: false));
        }

        Console.WriteLine();
        Console.WriteLine($"Всього документів у readers: {library.Readers.ListAll().Count()}");
    }

    private static (int Created, long GenerateMs, long InsertMs) Fill<T>(LiteRepository<T> repository, int count, Func<T> factory)
        where T : class, INoSqlDocument
    {
        var documents = new T[count];

        var generating = Stopwatch.StartNew();

        Parallel.For(
            0,
            count,
            new ParallelOptions { MaxDegreeOfParallelism = 8 },
            index => documents[index] = factory());

        generating.Stop();

        var inserting = Stopwatch.StartNew();

        // транзакція на весь пакет: без неї LiteDB робить окремий commit на кожен документ
        repository.Database.BeginTrans();

        foreach (var document in documents)
        {
            repository.AddAsync(document).GetAwaiter().GetResult();
        }

        repository.Database.Commit();
        inserting.Stop();

        return (count, generating.ElapsedMilliseconds, inserting.ElapsedMilliseconds);
    }

    private static async Task<int> ParallelWritesAsync<T>(LiteRepository<T> repository, int threads, int perThread, Func<T> factory)
        where T : class, INoSqlDocument
    {
        var created = 0;

        var workers = Enumerable.Range(0, threads).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < perThread; i++)
            {
                await repository.AddAsync(factory());
                Interlocked.Increment(ref created);
            }
        })).ToArray();

        await Task.WhenAll(workers);

        return created;
    }

    private static string Json(NoSqlLibrary library, int id, string collection, bool indent = true)
    {
        var document = library.Database.GetCollection(collection).FindById(id);

        return document is null
            ? "{ }"
            : JsonSerializer.Serialize(document, indent).ReplaceLineEndings(Environment.NewLine);
    }

    private static string Size()
    {
        return File.Exists(NoSqlStore.DatabaseFile)
            ? $"{new FileInfo(NoSqlStore.DatabaseFile).Length / 1024.0:0.#} КБ"
            : "0 КБ";
    }

    private static void Section(string title)
    {
        Console.WriteLine();
        Console.WriteLine($"===== {title} =====");
    }
}
