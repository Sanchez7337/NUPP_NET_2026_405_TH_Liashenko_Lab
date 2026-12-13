using System.ComponentModel.DataAnnotations;

namespace Library.Infrastructure.Models;

/// <summary>
/// Базова таблиця наслідування. Нащадки мають власні таблиці (Table-per-Type),
/// тому рядок книги лежить одразу в LibraryItems і в Books.
/// </summary>
public abstract class LibraryItemModel : IEntity
{
    public int Id { get; set; }

    [Display(Name = "Публічний ключ")]
    public Guid PublicId { get; set; } = Guid.NewGuid();

    [Required(ErrorMessage = "Вкажіть назву видання.")]
    [StringLength(160, ErrorMessage = "Назва не довша за 160 символів (як у схемі БД).")]
    [Display(Name = "Назва")]
    public string Title { get; set; } = string.Empty;

    [Range(1600, 2100, ErrorMessage = "Рік видання 1600..2100 — як CHECK CK_LibraryItems_PublicationYear.")]
    [Display(Name = "Рік видання")]
    public int PublicationYear { get; set; }

    [Display(Name = "Чи доступне")]
    public bool IsAvailable { get; set; } = true;
}
