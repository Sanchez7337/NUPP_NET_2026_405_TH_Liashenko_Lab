using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Книга так, як її бачить клієнт API: лише потрібні властивості, без службових полів бази.</summary>
public class BookModel
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public int PublicationYear { get; set; }

    public int PageCount { get; set; }

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }

    public string AuthorName { get; set; } = string.Empty;
}

/// <summary>
/// Тіло запиту для POST і PUT. Окрема модель, бо тут немає сенсу передавати
/// <see cref="BookModel.Id"/> (ключ видає сервер) і <see cref="BookModel.AuthorName"/>
/// (це похідне від автора, а не самостійні дані книги).
/// </summary>
public class BookWriteModel
{
    [Required(ErrorMessage = "Назва книги обов'язкова")]
    [StringLength(160, MinimumLength = 2, ErrorMessage = "Назва має бути від 2 до 160 символів")]
    public string Title { get; set; } = string.Empty;

    [Range(1600, 2100, ErrorMessage = "Рік видання має бути у межах 1600-2100")]
    public int PublicationYear { get; set; }

    [Range(1, 20000, ErrorMessage = "Сторінок має бути від 1 до 20000")]
    public int PageCount { get; set; }

    [Required(ErrorMessage = "ISBN обов'язковий")]
    [StringLength(20, MinimumLength = 10, ErrorMessage = "ISBN має бути від 10 до 20 символів")]
    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;

    /// <summary>Публічний ключ автора; null — книга без автора.</summary>
    public Guid? AuthorId { get; set; }
}
