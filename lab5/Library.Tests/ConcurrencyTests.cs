using Library.Common.Models;
using Library.Common.Services;
using Library.Common.Sync;

namespace Library.Tests;

[TestClass]
public sealed class ConcurrencyTests : TestStorageBase
{
    [TestMethod]
    public async Task CreateAsync_FromManyThreads_StoresEveryElement()
    {
        using var service = NewService<Book>("threads.json");
        const int batches = 8;
        const int perBatch = 250;

        await Task.WhenAll(Enumerable.Range(0, batches).Select(async _ =>
        {
            foreach (var book in CrudServiceAsyncTests.CreateBooks(perBatch))
            {
                await service.CreateAsync(book);
            }
        }));

        Assert.AreEqual(batches * perBatch, service.Count);
        Assert.AreEqual(batches * perBatch, service.Operations);
        Assert.AreEqual(batches * perBatch, service.Select(book => book.Id).Distinct().Count());
    }

    [TestMethod]
    public async Task ParallelCreate_ThroughParallellHelper_UsesCreateNew()
    {
        using var service = NewService<Book>("parallel.json");

        var created = await Parallell.CreateManyAsync(service, Parallell.DefaultBatchSize);

        Assert.AreEqual(Parallell.DefaultBatchSize, created);
        Assert.AreEqual(1000, service.Count);
        Assert.IsTrue(service.All(book => book.PageCount > 0 && !string.IsNullOrWhiteSpace(book.ISBN)));
    }

    [TestMethod]
    public async Task CreateManyParallelAsync_RunsSeveralServicesAtOnce()
    {
        using var books = NewService<Book>("many-books.json");
        using var magazines = NewService<Magazine>("many-magazines.json");
        using var authors = NewService<Author>("many-authors.json");

        var results = await Parallell.CreateManyParallelAsync(
            () => Parallell.CreateManyAsync(books, 400),
            () => Parallell.CreateManyAsync(magazines, 300),
            () => Parallell.CreateManyAsync(authors, 200));

        Assert.AreEqual(900, results.Sum());
        Assert.AreEqual(400, books.Count);
        Assert.AreEqual(300, magazines.Count);
        Assert.AreEqual(200, authors.Count);
    }

    [TestMethod]
    public async Task CreateManyAsync_WithFactory_CreatesMixedCollection()
    {
        using var service = NewService<LibraryItem>("mixed.json");

        var created = await Parallell.CreateManyAsync(
            service,
            120,
            () => Random.Shared.Next(2) == 0 ? Book.CreateNew() : Magazine.CreateNew());

        Assert.AreEqual(120, created);
        Assert.IsTrue(service.OfType<Book>().Any());
        Assert.IsTrue(service.OfType<Magazine>().Any());
    }

    [TestMethod]
    public async Task ConcurrentUpdateAndRemove_KeepCollectionConsistent()
    {
        using var service = NewService<Book>("stress.json");
        var books = CrudServiceAsyncTests.CreateBooks(600);

        foreach (var book in books)
        {
            await service.CreateAsync(book);
        }

        var doomed = books.Take(300).ToList();
        var survivors = books.Skip(300).ToList();

        var jobs = survivors
            .Select(async book =>
            {
                book.Title += "!";
                await service.UpdateAsync(book);
            })
            .Concat(doomed.Select(async book => await service.RemoveAsync(book)))
            .ToArray();

        await Task.WhenAll(jobs);

        var remaining = (await service.ReadAllAsync()).ToArray();

        Assert.AreEqual(300, service.Count);
        Assert.HasCount(300, remaining);
        Assert.IsTrue(remaining.All(book => survivors.Contains(book)));
        Assert.IsTrue(remaining.All(book => book.Title.EndsWith("!")));
    }

    [TestMethod]
    public async Task EnumerationWhileWriting_DoesNotThrow()
    {
        using var service = NewService<Book>("enumerate.json");
        await service.CreateAsync(Book.CreateNew());

        var writer = Parallell.CreateManyAsync(service, 1500);

        for (var i = 0; i < 50; i++)
        {
            _ = service.Count();
            _ = service.Sum(book => book.PageCount);
            _ = service.Max(book => book.PublicationYear);
            await Task.Delay(2);
        }

        await writer;

        Assert.AreEqual(1501, service.Count);
    }

    [TestMethod]
    public void RaceDemo_ProtectedCountersStayExact()
    {
        const int iterations = 50_000;

        var (withoutLock, withLock, withInterlocked) = Parallell.RaceDemo(iterations);

        Assert.AreEqual(iterations, withLock);
        Assert.AreEqual(iterations, withInterlocked);
        Assert.IsLessThanOrEqualTo(withoutLock, iterations, "Лічильник без захисту не може перевищити кількість ітерацій");
    }

    [TestMethod]
    public async Task SaveAsync_RespectsSingleWriter_WhenCalledFromManyThreads()
    {
        using var service = NewService<Book>("save-gate.json");

        foreach (var book in CrudServiceAsyncTests.CreateBooks(60))
        {
            await service.CreateAsync(book);
        }

        var errors = new List<string>();

        await Parallel.ForEachAsync(
            Enumerable.Range(1, 10),
            async (_, _) =>
            {
                if (!await service.SaveAsync())
                {
                    lock (errors)
                    {
                        errors.Add(service.LastSaveError ?? "невідома помилка");
                    }
                }
            });

        Assert.IsEmpty(errors);
        Assert.AreEqual(60, service.Count);
    }
}
