using Library.Nosql;
using Library.Nosql.Documents;
using Library.Nosql.Repositories;
using LiteDB;

namespace Library.Tests;

/// <summary>Кожний тест отримує окремий файл LiteDB у %TEMP% і видаляє його після перевірки.</summary>
public abstract class NoSqlTestBase
{
    private string _file = string.Empty;

    [TestInitialize]
    public void OpenDatabase()
    {
        var folder = Path.Combine(Path.GetTempPath(), "library-lab3-nosql");
        Directory.CreateDirectory(folder);

        _file = Path.Combine(folder, $"{Guid.NewGuid():N}.db");
        Store = new LiteRepository<BookDocument>(NoSqlStore.Open(_file), NoSqlStore.Collections.Books);
    }

    protected LiteRepository<BookDocument> Store { get; private set; } = null!;

    protected LiteRepository<T> Repo<T>(string name) where T : class, INoSqlDocument
        => new(Store.Database, name);

    [TestCleanup]
    public void CloseDatabase()
    {
        Store.Dispose();

        foreach (var candidate in new[] { _file, _file + "-log" })
        {
            if (File.Exists(candidate))
            {
                File.Delete(candidate);
            }
        }
    }
}

/// <summary>LiteDB кешує мапінги POCO на весь процес, тому ці тести йдуть послідовно з рештою.</summary>
[TestClass]
[DoNotParallelize]
public sealed class LiteRepositoryTests : NoSqlTestBase
{
    [TestMethod]
    public async Task AddAsync_AssignsIdFromCollection()
    {
        var book = BookDocument.CreateNew();

        await Store.AddAsync(book);

        Assert.AreNotEqual(0, book.Id);
        Assert.AreEqual(book.Title, (await Store.GetByIdAsync(book.Id)).Title);
    }

    [TestMethod]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.IsNull(await Store.GetByIdAsync(4242));
    }

    [TestMethod]
    public async Task FindByPublicIdAsync_FindsByBusinessKey()
    {
        var book = BookDocument.CreateNew();
        await Store.AddAsync(book);

        var found = await Store.FindByPublicIdAsync(book.PublicId);

        Assert.IsNotNull(found);
        Assert.AreEqual(book.Id, found!.Id);
        Assert.AreEqual(book.Title, found.Title);
        Assert.AreEqual(book.Author.FullName, found.Author.FullName);
    }

    [TestMethod]
    public async Task UpdateAsync_RewritesNestedAuthorAndTags()
    {
        var book = BookDocument.CreateNew();
        await Store.AddAsync(book);

        book.Author.FullName = "Іван Франко";
        book.IsAvailable = false;
        book.Tags.Add("checked-out");
        await Store.Update(book);

        var reloaded = await Store.GetByIdAsync(book.Id);

        Assert.AreEqual("Іван Франко", reloaded!.Author.FullName);
        Assert.IsFalse(reloaded.IsAvailable);
        CollectionAssert.Contains(reloaded.Tags, "checked-out");
    }

    [TestMethod]
    public async Task DeleteAsync_RemovesDocument()
    {
        var book = BookDocument.CreateNew();
        await Store.AddAsync(book);

        await Store.Delete(book);

        Assert.AreEqual(0, await Store.CountAsync());
        Assert.IsNull(await Store.GetByIdAsync(book.Id));
    }

    [TestMethod]
    public async Task Where_RunsOverDocumentFields()
    {
        for (var i = 0; i < 6; i++)
        {
            await Store.AddAsync(BookDocument.CreateNew());
            await Store.AddAsync(ThickBook());
        }

        var thick = Store.Where(document => document.PageCount > 1500);

        Assert.HasCount(6, thick);
        Assert.IsTrue(thick.All(document => document.PageCount > 1500));
    }

    [TestMethod]
    public async Task Page_SkipsAndTakesAndRejectsBadInput()
    {
        for (var i = 0; i < 9; i++)
        {
            await Store.AddAsync(BookDocument.CreateNew());
        }

        var second = Store.Page(2, 4);

        Assert.HasCount(4, second);
        Assert.HasCount(1, Store.Page(3, 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => { Store.Page(0, 4); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { Store.Page(1, 0); });
    }

    [TestMethod]
    public void UniqueIndex_RejectsDuplicatePublicId()
    {
        Store.EnsureIndex(document => document.PublicId, "idx_public_id", unique: true);

        var book = BookDocument.CreateNew();
        Store.AddAsync(book).GetAwaiter().GetResult();

        var clone = BookDocument.CreateNew();
        clone.PublicId = book.PublicId;

        Assert.Throws<LiteException>(() => Store.AddAsync(clone).GetAwaiter().GetResult());
    }

    [TestMethod]
    public async Task NestedHistory_SurvivesRoundTrip()
    {
        var readers = Repo<ReaderDocument>(NoSqlStore.Collections.Readers);

        var reader = ReaderDocument.CreateNew();
        reader.History.Clear();

        for (var i = 0; i < 3; i++)
        {
            reader.History.Add(new BorrowEntry { BookId = Guid.NewGuid(), Title = $"Книга {i}", BorrowedAt = DateTime.Now });
        }

        await readers.AddAsync(reader);

        var restored = await readers.GetByIdAsync(reader.Id);

        Assert.HasCount(3, restored!.History);
        Assert.AreEqual("Книга 1", restored.History[1].Title);
    }

    [TestMethod]
    public async Task ParallelAddAsync_KeepsEveryDocument()
    {
        const int threads = 4;
        const int perThread = 15;

        var workers = Enumerable.Range(0, threads).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < perThread; i++)
            {
                await Store.AddAsync(BookDocument.CreateNew());
            }
        })).ToArray();

        await Task.WhenAll(workers);

        Assert.AreEqual(threads * perThread, await Store.CountAsync());
        Assert.AreEqual(threads * perThread, (await Store.GetAllAsync()).Count());
    }

    private static BookDocument ThickBook()
    {
        var book = BookDocument.CreateNew();
        book.PageCount = 1800;

        return book;
    }
}

