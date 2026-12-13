using Library.Common.Models;
using Library.Common.Services;

namespace Library.Tests;

[TestClass]
public sealed class CrudServiceAsyncTests : TestStorageBase
{
    private CrudServiceAsync<Book> _service = null!;

    [TestInitialize]
    public void CreateService() => _service = NewService<Book>("crud-books.json");

    [TestMethod]
    public async Task CreateAsync_AddsElement_AndReturnsTrue()
    {
        var book = Book.CreateNew();

        Assert.IsTrue(await _service.CreateAsync(book));
        Assert.AreEqual(1, _service.Count);
        Assert.AreSame(book, await _service.ReadAsync(book.Id));
    }

    [TestMethod]
    public async Task CreateAsync_SameIdTwice_ReturnsFalseAndKeepsOneCopy()
    {
        var book = Book.CreateNew();

        await _service.CreateAsync(book);

        Assert.IsFalse(await _service.CreateAsync(book));
        Assert.AreEqual(1, _service.Count);
    }

    [TestMethod]
    public async Task CreateAsync_GeneratesIdForEmptyElement()
    {
        var book = Book.CreateNew();
        book.Id = Guid.Empty;

        Assert.IsTrue(await _service.CreateAsync(book));
        Assert.AreNotEqual(Guid.Empty, book.Id);
        Assert.AreEqual(1, _service.Count);
    }

    [TestMethod]
    public async Task CreateAsync_Null_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.CreateAsync(null!));
    }

    [TestMethod]
    public async Task ReadAsync_UnknownId_ReturnsNull()
    {
        Assert.IsNull(await _service.ReadAsync(Guid.NewGuid()));
    }

    [TestMethod]
    public async Task ReadAllAsync_ReturnsEveryElement()
    {
        var expected = CreateBooks(25);

        foreach (var book in expected)
        {
            await _service.CreateAsync(book);
        }

        var all = (await _service.ReadAllAsync()).ToArray();

        Assert.HasCount(expected.Count, all);
        Assert.IsTrue(expected.All(book => all.Contains(book)));
    }

    [TestMethod]
    public async Task UpdateAsync_ReplacesExistingElement()
    {
        var stored = Book.CreateNew();
        await _service.CreateAsync(stored);

        var replacement = new Book("Заміна", 2026, "Автор", 100, "978-0-0-0-0-0") { Id = stored.Id };

        Assert.IsTrue(await _service.UpdateAsync(replacement));
        Assert.AreSame(replacement, await _service.ReadAsync(stored.Id));
        Assert.AreEqual("Заміна", (await _service.ReadAsync(stored.Id))!.Title);
    }

    [TestMethod]
    public async Task UpdateAsync_ForMissingElement_ReturnsFalse()
    {
        Assert.IsFalse(await _service.UpdateAsync(Book.CreateNew()));
    }

    [TestMethod]
    public async Task UpdateAsync_Null_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => _service.UpdateAsync(null!));
    }

    [TestMethod]
    public async Task RemoveAsync_DeletesElementAndReturnsTrue()
    {
        var book = Book.CreateNew();
        await _service.CreateAsync(book);

        Assert.IsTrue(await _service.RemoveAsync(book));
        Assert.AreEqual(0, _service.Count);
        Assert.IsNull(await _service.ReadAsync(book.Id));
    }

    [TestMethod]
    public async Task RemoveAsync_ForMissingElement_ReturnsFalse()
    {
        Assert.IsFalse(await _service.RemoveAsync(Book.CreateNew()));
    }

    [TestMethod]
    public async Task RemoveAsync_Twice_ReturnsFalseTheSecondTime()
    {
        var book = Book.CreateNew();
        await _service.CreateAsync(book);

        await _service.RemoveAsync(book);

        Assert.IsFalse(await _service.RemoveAsync(book));
    }

    [TestMethod]
    public async Task Service_ImplementsEnumerable_AndWorksInsideLinq()
    {
        var expected = CreateBooks(12);

        foreach (var book in expected)
        {
            await _service.CreateAsync(book);
        }

        Assert.IsInstanceOfType<IEnumerable<Book>>(_service);
        Assert.AreEqual(12, _service.Count());
        Assert.AreEqual(expected.Sum(book => book.PageCount), _service.Sum(book => book.PageCount));
    }

    [TestMethod]
    public async Task ReadAllAsync_Pages_AreDisjointAndCoverWholeCollection()
    {
        foreach (var book in CreateBooks(50))
        {
            await _service.CreateAsync(book);
        }

        var pages = new List<Book>();

        for (var page = 1; page <= 5; page++)
        {
            pages.AddRange(await _service.ReadAllAsync(page, 10));
        }

        Assert.HasCount(50, pages);
        Assert.AreEqual(50, pages.Distinct().Count());
    }

    [TestMethod]
    public async Task ReadAllAsync_LastPage_ReturnsRemainder()
    {
        foreach (var book in CreateBooks(13))
        {
            await _service.CreateAsync(book);
        }

        var secondPage = (await _service.ReadAllAsync(2, 5)).ToArray();

        Assert.HasCount(5, secondPage);

        var thirdPage = (await _service.ReadAllAsync(3, 5)).ToArray();

        Assert.HasCount(3, thirdPage);
    }

    [TestMethod]
    public async Task ReadAllAsync_PageBeyondEnd_ReturnsEmpty()
    {
        await _service.CreateAsync(Book.CreateNew());

        Assert.IsEmpty(await _service.ReadAllAsync(999, 10));
    }

    [TestMethod]
    public async Task ReadAllAsync_SamePageTwice_ReturnsIdenticalOrder()
    {
        foreach (var book in CreateBooks(40))
        {
            await _service.CreateAsync(book);
        }

        var firstPage = (await _service.ReadAllAsync(1, 8)).Select(book => book.Id).ToArray();
        var again = (await _service.ReadAllAsync(1, 8)).Select(book => book.Id).ToArray();

        Assert.AreEqual(string.Join(",", firstPage), string.Join(",", again));
        Assert.IsTrue(firstPage.SequenceEqual(firstPage.OrderBy(id => id)), "Знімок впорядковано за Id");
    }

    [TestMethod]
    public async Task ReadAllAsync_NewElementShiftsPageByItsId()
    {
        foreach (var book in CreateBooks(10))
        {
            await _service.CreateAsync(book);
        }

        var inserted = Book.CreateNew();
        await _service.CreateAsync(inserted);

        var ids = (await _service.ReadAllAsync(1, 11)).Select(book => book.Id).ToArray();

        Assert.HasCount(11, ids);
        Assert.IsTrue(ids.SequenceEqual(ids.OrderBy(id => id)));
        Assert.IsNotNull(await _service.ReadAsync(inserted.Id));
    }

    [TestMethod]
    public async Task ReadAllAsync_InvalidPage_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.ReadAllAsync(0, 10));
    }

    [TestMethod]
    public async Task ReadAllAsync_InvalidAmount_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.ReadAllAsync(1, 0));
    }

    [TestMethod]
    public async Task Operations_TrackEachSuccessfulChange()
    {
        var book = Book.CreateNew();

        await _service.CreateAsync(book);
        await _service.UpdateAsync(book);
        await _service.RemoveAsync(book);
        await _service.CreateAsync(Book.CreateNew());

        Assert.AreEqual(4, _service.Operations);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyFilePath()
    {
        Assert.Throws<ArgumentException>(() => new CrudServiceAsync<Book>(" "));
    }

    internal static List<Book> CreateBooks(int count)
    {
        var books = new List<Book>(count);

        for (var i = 0; i < count; i++)
        {
            books.Add(Book.CreateNew());
        }

        return books;
    }
}
