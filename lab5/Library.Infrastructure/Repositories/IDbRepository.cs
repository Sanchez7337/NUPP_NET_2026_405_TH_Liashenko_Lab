using Library.Infrastructure.Models;

namespace Library.Infrastructure.Repositories;

/// <summary>
/// Те, чого канонічним 5 методам репозиторію не вистачає для CRUD-сервісу:
/// пошук за бізнес-ключем, пагінація, лічильник і підтвердження змін у БД.
/// </summary>
public interface IDbRepository<T> : IRepository<T> where T : class, IEntity
{
    Task<T?> FindByPublicIdAsync(Guid publicId);

    Task<IReadOnlyList<T>> ListAllAsync();

    Task<IReadOnlyList<T>> ListPageAsync(int page, int amount);

    Task<int> CountAsync();

    Task<bool> ExistsAsync(int id);

    Task<int> SaveChangesAsync();

    IQueryable<T> Query();
}
