using System.Text.Json.Serialization;
using Library.Common.Data;

namespace Library.Common.Models;

public class Book : LibraryItem, ICreateNew<Book>
{
    public string AuthorName { get; set; }
    public int PageCount { get; set; }
    public string ISBN { get; set; }

    // Подія
    public event Action<string>? BookBorrowed;

    // Конструктор
    [JsonConstructor]
    public Book(
        string title,
        int publicationYear,
        string authorName,
        int pageCount,
        string isbn)
        : base(title, publicationYear)
    {
        AuthorName = authorName;
        PageCount = pageCount;
        ISBN = isbn;
    }

    // Статична фабрика згенерованих даних
    public static Book CreateNew()
    {
        return new Book(
            RandomData.BookTitle(),
            RandomData.Int(1860, 2026),
            RandomData.ShortFullName(),
            RandomData.Int(24, 1400),
            RandomData.Isbn())
        {
            IsAvailable = RandomData.Chance(0.7)
        };
    }

    // Метод
    public void Borrow()
    {
        if (!IsAvailable)
        {
            Console.WriteLine($"Книга \"{Title}\" вже позичена.");
            return;
        }

        IsAvailable = false;
        BookBorrowed?.Invoke($"Книгу \"{Title}\" позичено читачеві.");
    }

    public override string GetInfo()
    {
        return $"Книга: {Title}; автор: {AuthorName}; сторінок: {PageCount}; ISBN: {ISBN}; доступна: {IsAvailable}";
    }
}
