namespace Library.Nosql.Repositories;

/// <summary>Репозиторій з лабораторної №4, але поверх документної бази.</summary>
public interface INoSqlRepository<T> where T : class
{
    Task<T> GetByIdAsync(int id);

    Task<IEnumerable<T>> GetAllAsync();

    Task AddAsync(T entity);

    Task Update(T entity);

    Task Delete(T entity);
}
