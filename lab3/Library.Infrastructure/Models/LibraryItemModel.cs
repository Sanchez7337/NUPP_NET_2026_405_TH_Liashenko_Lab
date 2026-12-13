namespace Library.Infrastructure.Models;

/// <summary>
/// Базова таблиця наслідування. Нащадки мають власні таблиці (Table-per-Type),
/// тому рядок книги лежить одразу в LibraryItems і в Books.
/// </summary>
public abstract class LibraryItemModel : IEntity
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = string.Empty;

    public int PublicationYear { get; set; }

    public bool IsAvailable { get; set; } = true;
}
