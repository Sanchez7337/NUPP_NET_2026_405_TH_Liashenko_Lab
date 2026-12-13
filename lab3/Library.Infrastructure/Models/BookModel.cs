using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class BookModel : LibraryItemModel, ICreateNew<BookModel>
{
    public string AuthorName { get; set; } = string.Empty;

    public int PageCount { get; set; }

    public string Isbn { get; set; } = string.Empty;

    // зв'язок один-до-багатьох: Author -> Books
    public int? AuthorId { get; set; }

    public AuthorModel? Author { get; set; }

    // зв'язок багато-до-багатьох: Reader <-> Book через таблицю-в'язку BorrowRecords
    public ICollection<BorrowRecordModel> Borrows { get; set; } = [];

    public static BookModel CreateNew()
    {
        return new BookModel
        {
            Title = RandomData.BookTitle(),
            PublicationYear = RandomData.Int(1860, 2026),
            AuthorName = RandomData.ShortFullName(),
            PageCount = RandomData.Int(24, 1400),
            Isbn = RandomData.Isbn(),
            IsAvailable = RandomData.Chance(0.7)
        };
    }
}
