using System.ComponentModel.DataAnnotations;

using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class ReaderModel : IEntity, ICreateNew<ReaderModel>
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Вкажіть ПІБ читача.")]
    [StringLength(80, ErrorMessage = "Не більше 80 символів.")]
    [Display(Name = "ПІБ")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Запишіть пошту читача.")]
    [StringLength(120, ErrorMessage = "Не більше 120 символів.")]
    [EmailAddress(ErrorMessage = "Це не електронна адреса.")]
    [Display(Name = "Пошта")]
    public string Email { get; set; } = string.Empty;

    [Range(0, 100, ErrorMessage = "Кількість видач 0..100 — як CHECK CK_Readers_BorrowedBooksCount.")]
    [Display(Name = "Кількість видач")]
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
