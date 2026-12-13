using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Автор у відповіді API.</summary>
public class AuthorModel
{
    public Guid Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public int BirthYear { get; set; }
}

/// <summary>
/// Тіло для POST і PUT. Кількість книг автора сюди не входить — це не введення
/// користувача, а наслідок зв'язку один-до-багатьох; її видно в
/// <c>GET /api/authors/{id}/books</c>.
/// </summary>
public class AuthorWriteModel
{
    [Required(ErrorMessage = "ПІБ автора обов'язковий")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "ПІБ має бути від 3 до 80 символів")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Країна обов'язкова")]
    [StringLength(40, MinimumLength = 2, ErrorMessage = "Країна має бути від 2 до 40 символів")]
    public string Country { get; set; } = string.Empty;

    [Range(1600, 2026, ErrorMessage = "Рік народження має бути у межах 1600-2026")]
    public int BirthYear { get; set; }
}
