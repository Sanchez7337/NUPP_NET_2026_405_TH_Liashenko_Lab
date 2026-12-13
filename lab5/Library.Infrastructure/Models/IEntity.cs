namespace Library.Infrastructure.Models;

/// <summary>
/// Модель бази даних має сурогатний цілочисельний ключ (автоінкремент) та
/// бізнес-ключ Guid, успадкований від доменних класів lab1/lab2.
/// </summary>
public interface IEntity
{
    int Id { get; set; }

    Guid PublicId { get; set; }
}
