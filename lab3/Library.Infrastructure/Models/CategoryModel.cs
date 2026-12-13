namespace Library.Infrastructure.Models;

public class CategoryModel : IEntity
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = string.Empty;

    public ICollection<MagazineModel> Magazines { get; set; } = [];

    public static string[] KnownNames { get; } =
    [
        "Техніка", "Наука", "Медицина", "Автомобілі", "Кулінарія",
        "Подорожі", "Історія", "Мистецтво", "Спорт", "Економіка"
    ];
}
