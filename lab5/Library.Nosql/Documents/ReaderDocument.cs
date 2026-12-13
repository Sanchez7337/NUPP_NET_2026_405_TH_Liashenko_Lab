using Library.Common.Data;
using Library.Common.Models;
using LiteDB;

namespace Library.Nosql.Documents;

public class BorrowEntry
{
    public Guid BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime BorrowedAt { get; set; }

    public DateTime? ReturnedAt { get; set; }
}

public class ReaderDocument : INoSqlDocument, ICreateNew<ReaderDocument>
{
    [BsonId]
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    // масив вкладених документів замість таблиці-в'язки BorrowRecords
    public List<BorrowEntry> History { get; set; } = [];

    public static ReaderDocument CreateNew()
    {
        var fullName = RandomData.FullName();

        var reader = new ReaderDocument
        {
            FullName = fullName,
            Email = RandomData.EmailFor(fullName)
        };

        for (var i = 0; i < RandomData.Int(0, 6); i++)
        {
            reader.History.Add(new BorrowEntry
            {
                BookId = Guid.NewGuid(),
                Title = RandomData.BookTitle(),
                BorrowedAt = DateTime.Now.AddDays(-RandomData.Int(1, 400)),
                ReturnedAt = RandomData.Chance(0.6) ? DateTime.Now.AddDays(-RandomData.Int(0, 30)) : null
            });
        }

        return reader;
    }
}
