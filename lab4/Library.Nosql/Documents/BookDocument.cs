using Library.Common.Data;
using Library.Common.Models;
using LiteDB;

namespace Library.Nosql.Documents;

public class BookDocument : INoSqlDocument, ICreateNew<BookDocument>
{
    [BsonId]
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public int PublicationYear { get; set; }

    public int PageCount { get; set; }

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;

    // вкладений об'єкт замість зовнішнього ключа AuthorId
    public AuthorInfo Author { get; set; } = new();

    // масив замість таблиці-в'язки
    public List<string> Tags { get; set; } = [];

    public static BookDocument CreateNew()
    {
        return new BookDocument
        {
            Title = RandomData.BookTitle(),
            PublicationYear = RandomData.Int(1860, 2026),
            PageCount = RandomData.Int(24, 1400),
            Isbn = RandomData.Isbn(),
            IsAvailable = RandomData.Chance(0.7),
            Author = new AuthorInfo
            {
                FullName = RandomData.FullName(),
                Country = RandomData.Country(),
                BirthYear = RandomData.Int(1800, 2000)
            },
            Tags = [RandomData.Category(), RandomData.Chance(0.4) ? "featured" : "archive"]
        };
    }
}
