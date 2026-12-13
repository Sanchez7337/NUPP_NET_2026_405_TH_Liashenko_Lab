using System.Text.Json.Serialization;
using Library.Common.Data;

namespace Library.Common.Models;

public class Reader : IIdentifiable, ICreateNew<Reader>
{
    public Guid Id { get; set; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public int BorrowedBooksCount { get; set; }

    // Конструктор
    [JsonConstructor]
    public Reader(string fullName, string email)
    {
        Id = Guid.NewGuid();
        FullName = fullName;
        Email = email;
        BorrowedBooksCount = 0;
    }

    // Статична фабрика згенерованих даних
    public static Reader CreateNew()
    {
        return new Reader(RandomData.FullName(), RandomData.Email())
        {
            BorrowedBooksCount = RandomData.Int(0, 14)
        };
    }

    // Метод
    public void BorrowBook()
    {
        BorrowedBooksCount++;
    }
}
