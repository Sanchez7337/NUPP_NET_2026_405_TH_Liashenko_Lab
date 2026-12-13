using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Читач у відповіді API.</summary>
public class ReaderModel
{
    public Guid Id { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public int BorrowedBooksCount { get; set; }
}

/// <summary>
/// Тіло для POST і PUT: <see cref="ReaderModel.BorrowedBooksCount"/> тут зайве —
/// лічильник веде база, а не клієнт.
/// </summary>
public class ReaderWriteModel
{
    [Required(ErrorMessage = "ПІБ читача обов'язковий")]
    [StringLength(80, MinimumLength = 3, ErrorMessage = "ПІБ має бути від 3 до 80 символів")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пошта обов'язкова")]
    [EmailAddress(ErrorMessage = "Пошта має бути коректною адресою")]
    [StringLength(120)]
    public string Email { get; set; } = string.Empty;
}
