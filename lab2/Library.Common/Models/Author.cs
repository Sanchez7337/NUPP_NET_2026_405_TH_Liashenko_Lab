using System.Text.Json.Serialization;
using Library.Common.Data;

namespace Library.Common.Models;

public class Author : IIdentifiable, ICreateNew<Author>
{
    public Guid Id { get; set; }
    public string FullName { get; set; }
    public string Country { get; set; }
    public int BirthYear { get; set; }

    // Конструктор
    [JsonConstructor]
    public Author(string fullName, string country, int birthYear)
    {
        Id = Guid.NewGuid();
        FullName = fullName;
        Country = country;
        BirthYear = birthYear;
    }

    // Статична фабрика згенерованих даних
    public static Author CreateNew()
    {
        return new Author(
            RandomData.FullName(),
            RandomData.Country(),
            RandomData.Int(1800, 2000));
    }

    // Метод
    public string GetInfo()
    {
        return $"{FullName}, країна: {Country}, рік народження: {BirthYear}";
    }
}
