using System.ComponentModel.DataAnnotations;

using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class AuthorModel : IEntity, ICreateNew<AuthorModel>
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Вкажіть ПІБ автора.")]
    [StringLength(80, ErrorMessage = "Не більше 80 символів.")]
    [Display(Name = "ПІБ")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Вкажіть країну.")]
    [StringLength(40, ErrorMessage = "Не більше 40 символів.")]
    [Display(Name = "Країна")]
    public string Country { get; set; } = string.Empty;

    [Range(1600, 2026, ErrorMessage = "Рік народження 1600..2026 — як CHECK CK_Authors_BirthYear.")]
    [Display(Name = "Рік народження")]
    public int BirthYear { get; set; }

    // зв'язок один-до-одного: Author <-> AuthorProfile (спільний первинний ключ)
    public AuthorProfileModel? Profile { get; set; }

    public ICollection<BookModel> Books { get; set; } = [];

    public static AuthorModel CreateNew()
    {
        return new AuthorModel
        {
            FullName = RandomData.FullName(),
            Country = RandomData.Country(),
            BirthYear = RandomData.Int(1800, 2000)
        };
    }
}
