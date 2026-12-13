using System.Text.Json.Serialization;

namespace Library.Common.Models;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "$kind")]
[JsonDerivedType(typeof(Book), "book")]
[JsonDerivedType(typeof(Magazine), "magazine")]
public abstract class LibraryItem : IIdentifiable
{
    private static int _totalItems;

    public Guid Id { get; set; }
    public string Title { get; set; }
    public int PublicationYear { get; set; }
    public bool IsAvailable { get; set; }

    // Статичне поле-лічильник
    public static int TotalItems => _totalItems;

    // Статичний конструктор
    static LibraryItem()
    {
        _totalItems = 0;
    }

    // Конструктор
    protected LibraryItem(string title, int publicationYear)
    {
        Id = Guid.NewGuid();
        Title = title;
        PublicationYear = publicationYear;
        IsAvailable = true;

        Interlocked.Increment(ref _totalItems);
    }

    // Метод
    public virtual string GetInfo()
    {
        return $"{Title}, {PublicationYear}, доступний: {IsAvailable}";
    }

    // Статичний метод
    public static string GetLibraryStatistics()
    {
        return $"Загальна кількість створених елементів: {_totalItems}";
    }
}
