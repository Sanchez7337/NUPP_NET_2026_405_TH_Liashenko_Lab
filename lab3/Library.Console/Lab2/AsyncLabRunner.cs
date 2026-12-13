using System.Diagnostics;
using System.Text.Json;
using Library.Common.Extensions;
using Library.Common.Models;
using Library.Common.Services;
using Library.Common.Sync;

namespace Library.ConsoleApp;

public static class AsyncLabRunner
{
    private const int BookCount = 1000;
    private const int MagazineCount = 350;
    private const int AuthorCount = 250;
    private const int ReaderCount = 250;

    public static string StorageFolder => Path.Combine(AppContext.BaseDirectory, "storage");

    public static async Task RunAllAsync()
    {
        await AsyncCrudWalkthroughAsync();
        await GenerateInParallelAsync();
        await ConcurrentSaveToFileAsync();
        SyncPrimitives.RunAll();
    }

    // Повний цикл CRUD через асинхронний сервіс
    public static async Task AsyncCrudWalkthroughAsync()
    {
        Section("Асинхронний CRUD сервіс: повний цикл");

        using var service = new CrudServiceAsync<Book>(Path.Combine(StorageFolder, "demo-books.json"));

        var first = Book.CreateNew();
        var second = Book.CreateNew();

        Console.WriteLine($"FilePath сервісу: {service.FilePath}");
        Console.WriteLine($"CreateAsync (перший): {await service.CreateAsync(first)}");
        Console.WriteLine($"CreateAsync (той самий Id вдруге): {await service.CreateAsync(first)}");
        Console.WriteLine($"CreateAsync (другий): {await service.CreateAsync(second)}");
        Console.WriteLine($"ReadAsync за існуючим Id: {(await service.ReadAsync(first.Id))?.ToShortDescription()}");
        Console.WriteLine($"ReadAsync за невідомим Id: {((await service.ReadAsync(Guid.NewGuid())) is null ? "null" : "знайдено")}");

        second.PageCount += 100;
        Console.WriteLine($"UpdateAsync: {await service.UpdateAsync(second)}, сторінок тепер {second.PageCount}");
        Console.WriteLine($"UpdateAsync для елемента, якого немає в колекції: {await service.UpdateAsync(Book.CreateNew())}");
        Console.WriteLine($"Всього в колекції: {service.Count}, лічильник операцій: {service.Operations}");

        Console.WriteLine("Сервіс реалізує IEnumerable<T> — перебираємо його напряму:");

        foreach (var book in service.Take(2))
        {
            Console.WriteLine($"  - {book.ToShortDescription()}");
        }

        Console.WriteLine($"RemoveAsync: {await service.RemoveAsync(first)}, лишилось: {service.Count}");
        Console.WriteLine($"SaveAsync: {await service.SaveAsync()}");
        Console.WriteLine($"Останнє збереження: {service.LastSavedAt:HH:mm:ss.fff}, помилка: {service.LastSaveError ?? "немає"}");
    }

    // Основне завдання: паралельно створити понад тисячу об'єктів і порахувати статистику
    public static async Task GenerateInParallelAsync()
    {
        Section($"Паралельне створення {BookCount + MagazineCount + AuthorCount + ReaderCount} об'єктів");

        using var bookService = new CrudServiceAsync<Book>(Path.Combine(StorageFolder, "books.json"));
        using var magazineService = new CrudServiceAsync<Magazine>(Path.Combine(StorageFolder, "magazines.json"));
        using var authorService = new CrudServiceAsync<Author>(Path.Combine(StorageFolder, "authors.json"));
        using var readerService = new CrudServiceAsync<Reader>(Path.Combine(StorageFolder, "readers.json"));

        Console.WriteLine($"Ядер CPU: {Environment.ProcessorCount}; створюємо через Parallell.CreateManyAsync + CreateNew()");

        var stopwatch = Stopwatch.StartNew();

        var perService = await Parallell.CreateManyParallelAsync(
            () => Parallell.CreateManyAsync(bookService, BookCount),
            () => Parallell.CreateManyAsync(magazineService, MagazineCount),
            () => Parallell.CreateManyAsync(authorService, AuthorCount),
            () => Parallell.CreateManyAsync(readerService, ReaderCount));

        stopwatch.Stop();

        var total = perService.Sum();

        Console.WriteLine($"Створено {total} об'єктів за {stopwatch.ElapsedMilliseconds} мс " +
                         $"(~{total * 1000L / Math.Max(1, stopwatch.ElapsedMilliseconds):N0} об/с)");
        Console.WriteLine($"По сервісах: книги {perService[0]}, журнали {perService[1]}, автори {perService[2]}, читачі {perService[3]}");
        Console.WriteLine($"Цілісність: у колекціях {bookService.Count + magazineService.Count + authorService.Count + readerService.Count}, " +
                         $"операцій через сервіс книг — {bookService.Operations}");
        Console.WriteLine(LibraryItem.GetLibraryStatistics());

        await SaveAllAsync(bookService, magazineService, authorService, readerService);

        ReportBooks((await bookService.ReadAllAsync()).ToArray());
        ReportMagazines((await magazineService.ReadAllAsync()).ToArray());
        ReportAuthors((await authorService.ReadAllAsync()).ToArray());
        ReportReaders((await readerService.ReadAllAsync()).ToArray());

        await PaginationDemoAsync(bookService);
    }

    public static async Task ConcurrentSaveToFileAsync()
    {
        Section("Кілька потоків одночасно зберігають один файл");

        using var service = new CrudServiceAsync<Magazine>(Path.Combine(StorageFolder, "race-save.json"));
        await Parallell.CreateManyAsync(service, MagazineCount);

        var saves = await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => service.SaveAsync()));

        Console.WriteLine($"Результат 4 одночасних SaveAsync: [{string.Join(", ", saves)}]");
        Console.WriteLine($"Файл: {service.FilePath}, {new FileInfo(service.FilePath).Length / 1024.0:F1} КБ");

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(service.FilePath));

        Console.WriteLine($"JSON після конкурентного запис лишився валідним, елементів: {document.RootElement.GetArrayLength()}");
        Console.WriteLine("SemaphoreSlim у SaveAsync чергує потоки; без нього записи перебили б один одного.");

        var (withoutLock, withLock, withInterlocked) = Parallell.RaceDemo();

        Console.WriteLine("\nПерегони лічильника на 200 000 інкрементів у 4 потоках:");
        Console.WriteLine($"без захисту: {withoutLock:N0} | lock: {withLock:N0} | Interlocked: {withInterlocked:N0} (очікувалось 200 000)");
    }

    private static async Task SaveAllAsync(
        CrudServiceAsync<Book> bookService,
        CrudServiceAsync<Magazine> magazineService,
        CrudServiceAsync<Author> authorService,
        CrudServiceAsync<Reader> readerService)
    {
        var results = await Task.WhenAll(
            bookService.SaveAsync(),
            magazineService.SaveAsync(),
            authorService.SaveAsync(),
            readerService.SaveAsync());

        Section("Збереження колекцій у серіалізованому вигляді");

        var files = new (string Path, bool Saved)[]
        {
            (bookService.FilePath, results[0]),
            (magazineService.FilePath, results[1]),
            (authorService.FilePath, results[2]),
            (readerService.FilePath, results[3])
        };

        foreach (var (path, saved) in files)
        {
            Console.WriteLine($"{Path.GetFileName(path),-16} {(saved ? "збережено" : "помилка"),-11} {new FileInfo(path).Length / 1024.0,9:F1} КБ");
        }

        var totalKb = files.Sum(file => new FileInfo(file.Path).Length) / 1024.0;
        Console.WriteLine($"Разом {totalKb:F1} КБ у папці {StorageFolder}");
    }

    private static void ReportBooks(IReadOnlyCollection<Book> books)
    {
        Section("Книги: мінімум / максимум / середнє (LINQ)");

        Numbers("Рік видання", books.Select(book => book.PublicationYear).ToArray());
        Numbers("Кількість сторінок", books.Select(book => book.PageCount).ToArray());

        var availableOld = books
            .Where(book => book.IsAvailable && book.PublicationYear < 2000)
            .Select(book => book.Title)
            .Distinct()
            .Take(3);

        Console.WriteLine($"Where + Select (доступні видання до 2000 р.): {string.Join(" | ", availableOld)}");

        var topPages = books
            .OrderByDescending(book => book.PageCount)
            .Select(book => $"{book.Title} ({book.PageCount})")
            .Take(3);

        Console.WriteLine($"OrderByDescending + Take (найтовстіші): {string.Join(" | ", topPages)}");

        var decades = books
            .GroupBy(book => book.PublicationYear / 10 * 10)
            .OrderByDescending(group => group.Count())
            .Take(3)
            .Select(group => $"{group.Key} р. x{group.Count()}");

        Console.WriteLine($"GroupBy (найпоширеніші десятиліття): {string.Join(" | ", decades)}");

        var pagesViaAggregate = books.Aggregate(0, (sum, book) => sum + book.PageCount);
        var parallelPages = books.AsParallel().Sum(book => book.PageCount);

        Console.WriteLine($"Aggregate (усі сторінки): {pagesViaAggregate:N0}, PLINQ Sum: {parallelPages:N0}");
        Console.WriteLine($"Унікальних авторів: {books.Select(book => book.AuthorName).Distinct().Count()}, " +
                         $"середнє сторінок для доступних: {books.Where(book => book.IsAvailable).Average(book => book.PageCount):F2}");
    }

    private static void ReportMagazines(IReadOnlyCollection<Magazine> magazines)
    {
        Section("Журнали: мінімум / максимум / середнє (LINQ)");

        Numbers("Рік видання", magazines.Select(magazine => magazine.PublicationYear).ToArray());
        Numbers("Номер випуску", magazines.Select(magazine => magazine.IssueNumber).ToArray());

        var categories = magazines
            .GroupBy(magazine => magazine.Category)
            .OrderByDescending(group => group.Count())
            .Select(group => $"{group.Key}: {group.Count()} (сер. № {group.Average(item => item.IssueNumber):F1})")
            .Take(3);

        Console.WriteLine($"GroupBy за категоріями: {string.Join(" | ", categories)}");
    }

    private static void ReportAuthors(IReadOnlyCollection<Author> authors)
    {
        Section("Автори: мінімум / максимум / середнє (LINQ)");

        Numbers("Рік народження", authors.Select(author => author.BirthYear).ToArray());

        var countries = authors
            .GroupBy(author => author.Country)
            .OrderByDescending(group => group.Count())
            .Select(group => $"{group.Key} x{group.Count()}")
            .Take(3);

        Console.WriteLine($"Найчисленніші країни: {string.Join(" | ", countries)}");
    }

    private static void ReportReaders(IReadOnlyCollection<Reader> readers)
    {
        Section("Читачі: мінімум / максимум / середнє (LINQ)");

        Numbers("Позичених книг", readers.Select(reader => reader.BorrowedBooksCount).ToArray());

        var mostActive = readers.OrderByDescending(reader => reader.BorrowedBooksCount).First();

        Console.WriteLine($"Активних (>7 книг): {readers.Count(reader => reader.BorrowedBooksCount > 7)}, " +
                         $"ТОП-читач: {mostActive.FullName} — {mostActive.BorrowedBooksCount} книг");
    }

    private static async Task PaginationDemoAsync(CrudServiceAsync<Book> bookService)
    {
        Section("Пагінація: ReadAllAsync(page, amount)");

        const int pageSize = 4;

        for (var page = 1; page <= 3; page++)
        {
            var items = await bookService.ReadAllAsync(page, pageSize);
            Console.WriteLine($"Сторінка {page}: {string.Join(" | ", items.Select(book => book.ToShortDescription()))}");
        }

        var outside = await bookService.ReadAllAsync(5000, pageSize);
        Console.WriteLine($"Сторінка за межами колекції повертає {outside.Count()} елементів.");

        try
        {
            await bookService.ReadAllAsync(0, pageSize);
        }
        catch (ArgumentOutOfRangeException exception)
        {
            Console.WriteLine($"Сторінка 0 => {exception.ParamName}: {exception.Message}");
        }
    }

    private static void Numbers(string label, int[] values)
    {
        Console.WriteLine(
            $"{label,-22} мін {values.Min(),6} | макс {values.Max(),6} | середнє {values.Average(),9:F2} | сума {values.Sum(),12:N0}");
    }

    private static void Section(string title)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"\n===== {title} =====");
        Console.ResetColor();
    }
}
