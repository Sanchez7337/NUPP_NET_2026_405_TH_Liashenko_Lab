using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class ReaderModel : IEntity, ICreateNew<ReaderModel>
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public int BorrowedBooksCount { get; set; }

    public ICollection<BorrowRecordModel> Borrows { get; set; } = [];

    public static ReaderModel CreateNew()
    {
        var fullName = RandomData.FullName();

        return new ReaderModel
        {
            FullName = fullName,
            Email = RandomData.EmailFor(fullName),
            BorrowedBooksCount = RandomData.Int(0, 14)
        };
    }
}
