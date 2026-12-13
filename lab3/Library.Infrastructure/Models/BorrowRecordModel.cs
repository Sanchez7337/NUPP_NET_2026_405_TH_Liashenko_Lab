using Library.Common.Data;

namespace Library.Infrastructure.Models;

/// <summary>Таблиця-в'язка з власними даними: реалізує багато-до-багатьох Reader &lt;-&gt; Book.</summary>
public class BorrowRecordModel : IEntity
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public int ReaderId { get; set; }

    public ReaderModel? Reader { get; set; }

    public int BookId { get; set; }

    public BookModel? Book { get; set; }

    public DateTime BorrowedAt { get; set; } = DateTime.Now;

    public DateTime? ReturnedAt { get; set; }

    public static DateTime RandomBorrowDate()
    {
        var start = new DateTime(2024, 1, 1);
        return start.AddDays(RandomData.Int(0, 720)).AddMinutes(RandomData.Int(0, 1_439));
    }
}
