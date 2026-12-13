namespace Library.Infrastructure.Repositories;

/// <summary>Канонічний інтерфейс репозиторію з методички.</summary>
public interface IRepository<T> where T : class
{
    Task<T> GetByIdAsync(int id);

    Task<IEnumerable<T>> GetAllAsync();

    Task AddAsync(T entity);

    Task Update(T entity);

    Task Delete(T entity);
}
