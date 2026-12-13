using System.ComponentModel.DataAnnotations;

using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class BookModel : LibraryItemModel, ICreateNew<BookModel>
{
    [Required(ErrorMessage = "Вкажіть автора рядком.")]
    [StringLength(80, ErrorMessage = "Не більше 80 символів.")]
    [Display(Name = "Автор (рядок)")]
    public string AuthorName { get; set; } = string.Empty;

    [Range(1, 20000, ErrorMessage = "Сторінок 1..20000 — як CHECK CK_Books_PageCount.")]
    [Display(Name = "Сторінок")]
    public int PageCount { get; set; }

    [Required(ErrorMessage = "Без ISBN не може бути запису.")]
    [StringLength(20, ErrorMessage = "ISBN не довший за 20 символів.")]
    [Display(Name = "ISBN")]
    public string Isbn { get; set; } = string.Empty;

    [Display(Name = "Автор із бази")]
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
