using Library.Common.Models;

namespace Library.Tests;

[TestClass]
public sealed class ModelGenerationTests
{
    private const int Samples = 300;

    [TestMethod]
    public void BookCreateNew_StaysInsideExpectedRanges()
    {
        for (var i = 0; i < Samples; i++)
        {
            var book = Book.CreateNew();

            Assert.IsFalse(string.IsNullOrWhiteSpace(book.Title));
            Assert.IsFalse(string.IsNullOrWhiteSpace(book.AuthorName));
            Assert.IsTrue(book.PublicationYear is >= 1860 and <= 2026, $"Рік {book.PublicationYear}");
            Assert.IsTrue(book.PageCount is >= 24 and <= 1400, $"Сторінок {book.PageCount}");
            Assert.StartsWith("978-", book.ISBN);
        }
    }

    [TestMethod]
    public void MagazineCreateNew_StaysInsideExpectedRanges()
    {
        for (var i = 0; i < Samples; i++)
        {
            var magazine = Magazine.CreateNew();

            Assert.IsFalse(string.IsNullOrWhiteSpace(magazine.Title));
            Assert.IsFalse(string.IsNullOrWhiteSpace(magazine.Category));
            Assert.IsFalse(string.IsNullOrWhiteSpace(magazine.Editor));
            Assert.IsTrue(magazine.PublicationYear is >= 1970 and <= 2026);
            Assert.IsTrue(magazine.IssueNumber is >= 1 and <= 520);
        }
    }

    [TestMethod]
    public void AuthorCreateNew_StaysInsideExpectedRanges()
    {
        for (var i = 0; i < Samples; i++)
        {
            var author = Author.CreateNew();

            Assert.IsFalse(string.IsNullOrWhiteSpace(author.FullName));
            Assert.IsFalse(string.IsNullOrWhiteSpace(author.Country));
            Assert.IsTrue(author.BirthYear is >= 1800 and <= 2000);
        }
    }

    [TestMethod]
    public void ReaderCreateNew_StaysInsideExpectedRanges()
    {
        for (var i = 0; i < Samples; i++)
        {
            var reader = Reader.CreateNew();

            Assert.IsFalse(string.IsNullOrWhiteSpace(reader.FullName));
            StringAssert.Contains(reader.Email, "@");
            Assert.IsEmpty(reader.Email.Where(symbol => symbol > 127).ToArray(), $"пошта не транслітерована: {reader.Email}");
            Assert.IsTrue(reader.BorrowedBooksCount is >= 0 and <= 14);
        }
    }

    [TestMethod]
    public void CreateNew_AlwaysReturnsFreshNonEmptyId()
    {
        var ids = new HashSet<Guid>();

        for (var i = 0; i < Samples; i++)
        {
            ids.Add(NextId<Book>());
            ids.Add(NextId<Magazine>());
            ids.Add(NextId<Author>());
            ids.Add(NextId<Reader>());
        }

        Assert.HasCount(Samples * 4, ids);
    }

    [TestMethod]
    public void Models_AreUsableThroughCrudServiceAsync()
    {
        Assert.IsInstanceOfType<IIdentifiable>(Book.CreateNew());
        Assert.IsInstanceOfType<IIdentifiable>(Magazine.CreateNew());
        Assert.IsInstanceOfType<IIdentifiable>(Author.CreateNew());
        Assert.IsInstanceOfType<IIdentifiable>(Reader.CreateNew());
    }

    private static Guid NextId<T>() where T : class, IIdentifiable, ICreateNew<T> => T.CreateNew().Id;
}
