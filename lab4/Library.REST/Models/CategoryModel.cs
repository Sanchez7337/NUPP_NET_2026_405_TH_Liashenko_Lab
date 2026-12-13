using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Категорія журналів у відповіді API.</summary>
public class CategoryModel
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;
}

/// <summary>Тіло для POST і PUT: у категорії більше немає чого передавати.</summary>
public class CategoryWriteModel
{
    [Required(ErrorMessage = "Назва категорії обов'язкова")]
    [StringLength(40, MinimumLength = 2, ErrorMessage = "Назва має бути від 2 до 40 символів")]
    public string Name { get; set; } = string.Empty;
}
