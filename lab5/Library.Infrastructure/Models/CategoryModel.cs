using System.ComponentModel.DataAnnotations;

namespace Library.Infrastructure.Models;

public class CategoryModel : IEntity
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Вкажіть назву категорії.")]
    [StringLength(40, ErrorMessage = "Не більше 40 символів.")]
    [Display(Name = "Назва")]
    public string Name { get; set; } = string.Empty;

    public ICollection<MagazineModel> Magazines { get; set; } = [];

    public static string[] KnownNames { get; } =
    [
        "Техніка", "Наука", "Медицина", "Автомобілі", "Кулінарія",
        "Подорожі", "Історія", "Мистецтво", "Спорт", "Економіка"
    ];
}
