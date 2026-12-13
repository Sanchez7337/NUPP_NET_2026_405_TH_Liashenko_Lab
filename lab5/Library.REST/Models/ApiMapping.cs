using DbModels = Library.Infrastructure.Models;

namespace Library.REST.Models;

/// <summary>
/// Перетворення моделей бази (Library.Infrastructure) на моделі API і навпаки.
/// Контролери бачать лише класи з папки Models — сутності EF наружу не виходять.
/// </summary>
public static class ApiMapping
{
    public static BookModel ToApi(this DbModels.BookModel book) => new()
    {
        Id = book.PublicId,
        Title = book.Title,
        PublicationYear = book.PublicationYear,
        PageCount = book.PageCount,
        Isbn = book.Isbn,
        IsAvailable = book.IsAvailable,
        AuthorName = book.AuthorName,
    };

    public static MagazineModel ToApi(this DbModels.MagazineModel magazine) => new()
    {
        Id = magazine.PublicId,
        Title = magazine.Title,
        PublicationYear = magazine.PublicationYear,
        IssueNumber = magazine.IssueNumber,
        IsAvailable = magazine.IsAvailable,
    };

    public static AuthorModel ToApi(this DbModels.AuthorModel author) => new()
    {
        Id = author.PublicId,
        FullName = author.FullName,
        Country = author.Country,
        BirthYear = author.BirthYear,
    };

    public static ReaderModel ToApi(this DbModels.ReaderModel reader) => new()
    {
        Id = reader.PublicId,
        FullName = reader.FullName,
        Email = reader.Email,
        BorrowedBooksCount = reader.BorrowedBooksCount,
    };

    public static CategoryModel ToApi(this DbModels.CategoryModel category) => new()
    {
        Id = category.PublicId,
        Name = category.Name,
    };

    public static BorrowModel ToApi(this DbModels.BorrowRecordModel borrow) => new()
    {
        Id = borrow.PublicId,
        BookId = borrow.Book?.PublicId ?? Guid.Empty,
        BookTitle = borrow.Book?.Title ?? string.Empty,
        BorrowedAt = borrow.BorrowedAt,
        ReturnedAt = borrow.ReturnedAt,
    };

    /// <summary>Заповнює модель бази даними з запиту; ключі (Id, PublicId) лишаються як були.</summary>
    public static void Apply(this DbModels.BookModel book, BookWriteModel model, string authorName, int? authorKey)
    {
        book.Title = model.Title;
        book.PublicationYear = model.PublicationYear;
        book.PageCount = model.PageCount;
        book.Isbn = model.Isbn;
        book.IsAvailable = model.IsAvailable;
        book.AuthorName = authorName;
        book.AuthorId = authorKey;
    }

    public static void Apply(this DbModels.MagazineModel magazine, MagazineWriteModel model)
    {
        magazine.Title = model.Title;
        magazine.PublicationYear = model.PublicationYear;
        magazine.IssueNumber = model.IssueNumber;
        magazine.IsAvailable = model.IsAvailable;
    }

    public static void Apply(this DbModels.AuthorModel author, AuthorWriteModel model)
    {
        author.FullName = model.FullName;
        author.Country = model.Country;
        author.BirthYear = model.BirthYear;
    }

    public static void Apply(this DbModels.ReaderModel reader, ReaderWriteModel model)
    {
        reader.FullName = model.FullName;
        reader.Email = model.Email;
    }

    public static void Apply(this DbModels.CategoryModel category, CategoryWriteModel model)
    {
        category.Name = model.Name;
    }
}
