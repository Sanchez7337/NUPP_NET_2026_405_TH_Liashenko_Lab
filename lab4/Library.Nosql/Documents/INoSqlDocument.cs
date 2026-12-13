using LiteDB;

namespace Library.Nosql.Documents;

/// <summary>Та сама пара ключів, що й у реляційній моделі: цілочисельний Id + бізнес-ключ Guid.</summary>
public interface INoSqlDocument
{
    int Id { get; set; }

    Guid PublicId { get; set; }
}
