using System.Text.Json;
using Library.Common.Models;
using Library.Common.Services;

namespace Library.Tests;

[TestClass]
public sealed class PersistenceTests : TestStorageBase
{
    [TestMethod]
    public async Task SaveAsync_WritesSerializedCollectionToFile()
    {
        using var service = NewService<Book>("books.json");

        foreach (var book in CrudServiceAsyncTests.CreateBooks(7))
        {
            await service.CreateAsync(book);
        }

        Assert.IsTrue(await service.SaveAsync());
        Assert.IsTrue(File.Exists(service.FilePath));

        var restored = JsonSerializer.Deserialize<Book[]>(await File.ReadAllTextAsync(service.FilePath));

        Assert.IsNotNull(restored);
        Assert.HasCount(7, restored);
        Assert.IsTrue(restored.Select(item => item.Id).SequenceEqual(service.Select(item => item.Id)));
    }

    [TestMethod]
    public async Task SaveAsync_CreatesMissingDirectory()
    {
        using var service = NewService<Book>(Path.Combine("cache", "deep", "books.json"));

        await service.CreateAsync(Book.CreateNew());

        Assert.IsTrue(await service.SaveAsync());
        Assert.IsTrue(File.Exists(service.FilePath));
    }

    [TestMethod]
    public async Task SaveAsync_OverwritesPreviousContent()
    {
        using var service = NewService<Book>("overwrite.json");
        var books = CrudServiceAsyncTests.CreateBooks(5);

        foreach (var book in books)
        {
            await service.CreateAsync(book);
        }

        await service.SaveAsync();

        foreach (var book in books.Take(3))
        {
            await service.RemoveAsync(book);
        }

        await service.SaveAsync();

        var restored = JsonSerializer.Deserialize<Book[]>(await File.ReadAllTextAsync(service.FilePath));

        Assert.HasCount(2, restored!);
    }

    [TestMethod]
    public async Task SaveAsync_KeepsDerivedTypesInPolymorphicCollection()
    {
        using var service = NewService<LibraryItem>("items.json");

        await service.CreateAsync(Book.CreateNew());
        await service.CreateAsync(Magazine.CreateNew());

        Assert.IsTrue(await service.SaveAsync());

        var json = await File.ReadAllTextAsync(service.FilePath);
        var restored = JsonSerializer.Deserialize<LibraryItem[]>(json);

        StringAssert.Contains(json, "$kind");
        Assert.IsNotNull(restored);
        Assert.IsInstanceOfType<Book>(restored.Single(item => item is Book));
        Assert.IsInstanceOfType<Magazine>(restored.Single(item => item is Magazine));
    }

    [TestMethod]
    public async Task SaveAsync_ReturnsFalseAndStoresError_WhenTargetIsNotAFile()
    {
        Directory.CreateDirectory(For("directory-instead-of-file"));
        using var service = NewService<Book>("directory-instead-of-file");

        await service.CreateAsync(Book.CreateNew());

        Assert.IsFalse(await service.SaveAsync());
        Assert.IsNotNull(service.LastSaveError);
        Assert.IsNull(service.LastSavedAt);
    }

    [TestMethod]
    public async Task SaveAsync_ConcurrentCalls_KeepFileValid()
    {
        using var service = NewService<Magazine>("race.json");

        foreach (var magazine in CreateMagazines(150))
        {
            await service.CreateAsync(magazine);
        }

        var results = await Task.WhenAll(Enumerable.Range(1, 8).Select(_ => service.SaveAsync()));

        Assert.IsTrue(results.All(saved => saved));

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(service.FilePath));

        Assert.AreEqual(150, document.RootElement.GetArrayLength());
    }

    [TestMethod]
    public async Task LastSavedAt_ChangesAfterSuccessfulSave()
    {
        using var service = NewService<Book>("timestamps.json");
        await service.CreateAsync(Book.CreateNew());

        await service.SaveAsync();
        var first = service.LastSavedAt;

        await Task.Delay(30);
        await service.SaveAsync();

        Assert.IsNotNull(first);
        Assert.IsTrue(service.LastSavedAt > first);
    }

    [TestMethod]
    public void FilePath_IsNormalizedToAbsolutePath()
    {
        using var service = new CrudServiceAsync<Book>("books-relative.json");

        Assert.AreEqual(Path.GetFullPath("books-relative.json"), service.FilePath);
    }

    private static IEnumerable<Magazine> CreateMagazines(int count)
    {
        for (var i = 0; i < count; i++)
        {
            yield return Magazine.CreateNew();
        }
    }
}
