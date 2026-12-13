using Library.Infrastructure;
using Library.Infrastructure.Models;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Library.Tests;

public abstract class EfTestBase
{
    private string _file = string.Empty;

    [TestInitialize]
    public void CreateDatabase()
    {
        var folder = Path.Combine(Path.GetTempPath(), "library-lab3-tests");
        Directory.CreateDirectory(folder);

        _file = Path.Combine(folder, $"{Guid.NewGuid():N}.db");
        Context = LibraryContext.CreateForFile(_file);
        Context.Database.EnsureCreated();
    }

    protected LibraryContext Context { get; private set; } = null!;

    protected EfCrudServiceAsync<T> Service<T>() where T : class, IEntity
        => new(new Repository<T>(Context));

    protected Repository<T> Repo<T>() where T : class, IEntity => new(Context);

    [TestCleanup]
    public void DeleteDatabase()
    {
        Context.Dispose();
        SqliteConnection.ClearAllPools();

        foreach (var candidate in new[] { _file, _file + "-wal", _file + "-shm", _file + "-journal" })
        {
            if (File.Exists(candidate))
            {
                File.Delete(candidate);
            }
        }
    }
}

[TestClass]
public sealed class RepositoryTests : EfTestBase
{
    [TestMethod]
    public async Task AddAsync_KeyComesFromDatabase()
    {
        var book = BookModel.CreateNew();

        await Repo<BookModel>().AddAsync(book);
        await Context.SaveChangesAsync();

        Assert.AreNotEqual(0, book.Id);
        Assert.AreEqual(book.PublicId, (await Repo<BookModel>().GetByIdAsync(book.Id)).PublicId);
    }

    [TestMethod]
    public async Task GetByIdAsync_UnknownId_ReturnsNull()
    {
        Assert.IsNull(await Repo<BookModel>().GetByIdAsync(4242));
    }

    [TestMethod]
    public async Task GetAllAsync_IsOrderedById()
    {
        await CreateBooks(6);

        var ids = (await Repo<BookModel>().GetAllAsync()).Select(book => book.Id).ToArray();

        Assert.HasCount(6, ids);
        Assert.IsTrue(ids.SequenceEqual(ids.OrderBy(id => id)));
    }

    [TestMethod]
    public async Task UpdateAsync_PersistsChangedColumn()
    {
        var book = BookModel.CreateNew();
        await Repo<BookModel>().AddAsync(book);
        await Context.SaveChangesAsync();

        book.PageCount = 777;
        await Repo<BookModel>().Update(book);
        await Context.SaveChangesAsync();

        Assert.AreEqual(777, (await Repo<BookModel>().GetByIdAsync(book.Id)).PageCount);
    }

    [TestMethod]
    public async Task DeleteAsync_RemovesRow()
    {
        var book = BookModel.CreateNew();
        await Repo<BookModel>().AddAsync(book);
        await Context.SaveChangesAsync();

        await Repo<BookModel>().Delete(book);
        await Context.SaveChangesAsync();

        Assert.AreEqual(0, await Repo<BookModel>().CountAsync());
    }

    [TestMethod]
    public async Task ListPageAsync_SkipsAndTakes()
    {
        await CreateBooks(10);

        var first = await Repo<BookModel>().ListPageAsync(1, 4);
        var second = await Repo<BookModel>().ListPageAsync(2, 4);
        var third = await Repo<BookModel>().ListPageAsync(3, 4);

        Assert.HasCount(4, first);
        Assert.HasCount(2, third);
        Assert.AreEqual(first[3].Id + 1, second[0].Id);
        Assert.AreEqual(second[3].Id + 1, third[0].Id);
    }

    [TestMethod]
    public async Task ExistsAsync_KnowsBothAnswers()
    {
        var book = BookModel.CreateNew();
        await Repo<BookModel>().AddAsync(book);
        await Context.SaveChangesAsync();

        Assert.IsTrue(await Repo<BookModel>().ExistsAsync(book.Id));
        Assert.IsFalse(await Repo<BookModel>().ExistsAsync(book.Id + 999));
    }

    private async Task CreateBooks(int count)
    {
        for (var i = 0; i < count; i++)
        {
            await Repo<BookModel>().AddAsync(BookModel.CreateNew());
        }

        await Context.SaveChangesAsync();
    }
}

[TestClass]
public sealed class CrudServiceOverRepositoryTests : EfTestBase
{
    [TestMethod]
    public async Task CreateThenSave_WritesRows()
    {
        await using var service = Service<AuthorModel>();

        Assert.IsTrue(await service.CreateAsync(AuthorModel.CreateNew()));
        Assert.IsTrue(await service.CreateAsync(AuthorModel.CreateNew()));
        Assert.AreEqual(0, service.Count);

        Assert.IsTrue(await service.SaveAsync());
        Assert.AreEqual(2, service.Count);
        Assert.IsNotNull(service.LastSavedAt);
        Assert.IsNull(service.LastSaveError);
    }

    [TestMethod]
    public async Task CreateAsync_SameGuidTwice_IsRejected()
    {
        await using var service = Service<AuthorModel>();
        var author = AuthorModel.CreateNew();

        Assert.IsTrue(await service.CreateAsync(author));
        Assert.IsTrue(await service.SaveAsync());
        Assert.IsFalse(await service.CreateAsync(author));
    }

    [TestMethod]
    public async Task ReadAsync_UnknownGuid_ReturnsNull()
    {
        await using var service = Service<AuthorModel>();

        Assert.IsNull(await service.ReadAsync(Guid.NewGuid()));
    }

    [TestMethod]
    public async Task ReadAsync_FindsByBusinessKey()
    {
        await using var service = Service<ReaderModel>();
        var reader = ReaderModel.CreateNew();

        await service.CreateAsync(reader);
        await service.SaveAsync();

        var restored = await service.ReadAsync(reader.PublicId);

        Assert.IsNotNull(restored);
        Assert.AreEqual(reader.FullName, restored!.FullName);
        Assert.AreEqual(reader.Id, restored.Id);
    }

    [TestMethod]
    public async Task UpdateAsync_ForMissingElement_ReturnsFalse()
    {
        await using var service = Service<ReaderModel>();

        Assert.IsFalse(await service.UpdateAsync(ReaderModel.CreateNew()));
    }

    [TestMethod]
    public async Task UpdateAsync_ChangesRowInDatabase()
    {
        await using var service = Service<ReaderModel>();
        var reader = ReaderModel.CreateNew();

        await service.CreateAsync(reader);
        await service.SaveAsync();

        reader.BorrowedBooksCount = 13;

        Assert.IsTrue(await service.UpdateAsync(reader));
        Assert.IsTrue(await service.SaveAsync());
        Assert.AreEqual(13, (await service.ReadAsync(reader.PublicId))!.BorrowedBooksCount);
    }

    [TestMethod]
    public async Task RemoveAsync_DeletesAfterSave()
    {
        await using var service = Service<ReaderModel>();
        var reader = ReaderModel.CreateNew();

        await service.CreateAsync(reader);
        await service.SaveAsync();

        Assert.IsTrue(await service.RemoveAsync(reader));
        Assert.IsTrue(await service.SaveAsync());
        Assert.AreEqual(0, service.Count);
    }

    [TestMethod]
    public async Task ReadAllAsync_RejectsBadPage()
    {
        await using var service = Service<ReaderModel>();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ReadAllAsync(0, 5));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.ReadAllAsync(1, 0));
    }

    [TestMethod]
    public async Task ReadAllAsync_PageBeyondTable_IsEmpty()
    {
        await using var service = Service<BookModel>();

        for (var i = 0; i < 7; i++)
        {
            await service.CreateAsync(BookModel.CreateNew());
        }

        await service.SaveAsync();

        Assert.HasCount(7, await service.ReadAllAsync(1, 7));
        Assert.IsEmpty(await service.ReadAllAsync(5, 7));
    }

    [TestMethod]
    public void Enumeration_LoadsTableThroughService()
    {
        using var service = Service<BookModel>();

        for (var i = 0; i < 5; i++)
        {
            service.CreateAsync(BookModel.CreateNew()).GetAwaiter().GetResult();
        }

        service.SaveAsync().GetAwaiter().GetResult();

        Assert.AreEqual(5, service.Count());
    }
}

[TestClass]
public sealed class SchemaMappingTests : EfTestBase
{
    [TestMethod]
    public async Task TablePerType_SplitsRowsBetweenBaseAndDerivedTables()
    {
        var book = BookModel.CreateNew();
        var magazine = MagazineModel.CreateNew();

        Context.Books.Add(book);
        Context.Magazines.Add(magazine);
        await Context.SaveChangesAsync();

        Assert.AreEqual(2, await Context.LibraryItems.CountAsync());
        Assert.AreEqual(1, await Context.LibraryItems.OfType<BookModel>().CountAsync());
        Assert.AreEqual(1, await Context.LibraryItems.OfType<MagazineModel>().CountAsync());

        Assert.AreEqual(2, RawCount("LibraryItems"));
        Assert.AreEqual(1, RawCount("Books"));
        Assert.AreEqual(1, RawCount("Magazines"));
    }

    [TestMethod]
    public async Task OneToOne_ProfileSharesAuthorKey()
    {
        var author = AuthorModel.CreateNew();
        author.Profile = new AuthorProfileModel { Bio = "тест", Email = "a@b.c", BooksInPrint = 3 };

        Context.Authors.Add(author);
        await Context.SaveChangesAsync();

        var loaded = await Context.Authors.Include(item => item.Profile).FirstAsync();

        Assert.IsNotNull(loaded.Profile);
        Assert.AreEqual(loaded.Id, loaded.Profile!.Id);
    }

    [TestMethod]
    public async Task ManyToMany_ExplicitJoinTableStoresPayload()
    {
        var reader = ReaderModel.CreateNew();
        var book = BookModel.CreateNew();

        Context.Readers.Add(reader);
        Context.Books.Add(book);
        await Context.SaveChangesAsync();

        Context.BorrowRecords.Add(new BorrowRecordModel { ReaderId = reader.Id, BookId = book.Id, BorrowedAt = DateTime.Now });
        await Context.SaveChangesAsync();

        Assert.AreEqual(1, RawCount("BorrowRecords"));

        var loaded = await Context.BorrowRecords.Include(item => item.Book).Include(item => item.Reader).FirstAsync();

        Assert.AreEqual(book.Title, loaded.Book!.Title);
        Assert.AreEqual(reader.FullName, loaded.Reader!.FullName);
    }

    [TestMethod]
    public async Task ManyToMany_SkipNavigationUsesLinkTable()
    {
        var first = new CategoryModel { Name = "Техніка" };

        var magazine = MagazineModel.CreateNew();
        magazine.Categories.Add(first);

        Context.Categories.Add(first);
        Context.Magazines.Add(magazine);
        await Context.SaveChangesAsync();

        Assert.AreEqual(1, RawCount("MagazineCategories"));
        Assert.HasCount(1, (await Context.Magazines.Include(item => item.Categories).FirstAsync()).Categories);
    }

    [TestMethod]
    public async Task CheckConstraint_RejectsImpossiblePageCount()
    {
        var broken = BookModel.CreateNew();
        broken.PageCount = 99_999;

        Context.Books.Add(broken);

        await Assert.ThrowsAsync<DbUpdateException>(() => Context.SaveChangesAsync());
    }

    [TestMethod]
    public async Task UniqueIndex_RejectsSamePublicId()
    {
        var book = BookModel.CreateNew();
        Context.Books.Add(book);
        await Context.SaveChangesAsync();

        var clone = BookModel.CreateNew();
        clone.PublicId = book.PublicId;
        clone.Isbn = RandomIsbn();

        Context.Books.Add(clone);

        await Assert.ThrowsAsync<DbUpdateException>(() => Context.SaveChangesAsync());
    }

    [TestMethod]
    public async Task CascadeDelete_RemovesJoinRows()
    {
        var reader = ReaderModel.CreateNew();
        var book = BookModel.CreateNew();

        Context.Readers.Add(reader);
        Context.Books.Add(book);
        await Context.SaveChangesAsync();

        Context.BorrowRecords.Add(new BorrowRecordModel { ReaderId = reader.Id, BookId = book.Id });
        await Context.SaveChangesAsync();

        Context.Readers.Remove(reader);
        await Context.SaveChangesAsync();

        Assert.AreEqual(0, RawCount("BorrowRecords"));
    }

    [TestMethod]
    public async Task SetNullDelete_KeepsBooksButClearsAuthor()
    {
        var author = AuthorModel.CreateNew();
        Context.Authors.Add(author);
        await Context.SaveChangesAsync();

        var book = BookModel.CreateNew();
        book.AuthorId = author.Id;
        Context.Books.Add(book);
        await Context.SaveChangesAsync();

        Context.Authors.Remove(author);
        await Context.SaveChangesAsync();

        var reloaded = await Context.Books.FirstAsync();
        Assert.IsNull(reloaded.AuthorId);
    }

    private int RawCount(string table)
    {
        var connection = Context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{table}\";";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static string RandomIsbn()
    {
        return $"978-0-{Random.Shared.Next(10000, 99999)}-{Random.Shared.Next(10, 99)}-{Random.Shared.Next(0, 9)}";
    }
}

[TestClass]
public sealed class DatabaseConcurrencyTests : EfTestBase
{
    [TestMethod]
    public async Task EightThreads_CreateReaders_AndAllPersist()
    {
        await using var service = Service<ReaderModel>();
        const int threads = 8;
        const int perThread = 20;

        var workers = Enumerable.Range(0, threads).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < perThread; i++)
            {
                await service.CreateAsync(ReaderModel.CreateNew());
            }
        })).ToArray();

        await Task.WhenAll(workers);

        Assert.IsTrue(await service.SaveAsync());
        Assert.AreEqual(threads * perThread, service.Count);
    }

    [TestMethod]
    public async Task ParallelCreate_DoesNotProduceDuplicateGuids()
    {
        await using var service = Service<BookModel>();

        var workers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            for (var i = 0; i < 25; i++)
            {
                await service.CreateAsync(BookModel.CreateNew());
            }
        })).ToArray();

        await Task.WhenAll(workers);
        await service.SaveAsync();

        var ids = service.Select(book => book.PublicId).ToArray();

        Assert.HasCount(100, ids);
        Assert.AreEqual(100, ids.Distinct().Count());
    }
}
