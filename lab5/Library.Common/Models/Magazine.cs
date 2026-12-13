using System.Text.Json.Serialization;
using Library.Common.Data;

namespace Library.Common.Models;

public class Magazine : LibraryItem, ICreateNew<Magazine>
{
    public int IssueNumber { get; set; }
    public string Category { get; set; }
    public string Editor { get; set; }

    // Конструктор
    [JsonConstructor]
    public Magazine(
        string title,
        int publicationYear,
        int issueNumber,
        string category,
        string editor)
        : base(title, publicationYear)
    {
        IssueNumber = issueNumber;
        Category = category;
        Editor = editor;
    }

    // Статична фабрика згенерованих даних
    public static Magazine CreateNew()
    {
        return new Magazine(
            RandomData.MagazineTitle(),
            RandomData.Int(1970, 2026),
            RandomData.Int(1, 520),
            RandomData.Category(),
            RandomData.ShortFullName())
        {
            IsAvailable = RandomData.Chance(0.85)
        };
    }

    // Метод
    public override string GetInfo()
    {
        return $"Журнал: {Title}; номер: {IssueNumber}; категорія: {Category}; редактор: {Editor}";
    }
}
