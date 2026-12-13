using Library.Infrastructure.Models;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure.Repositories;

/// <summary>Реалізація шаблону Репозиторій поверх Entity Framework Core.</summary>
public class Repository<T> : IDbRepository<T> where T : class, IEntity
{
    private readonly LibraryContext _context;
    private readonly DbSet<T> _set;

    public Repository(LibraryContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
        _set = context.Set<T>();
    }

    public LibraryContext Context => _context;

    public async Task<T> GetByIdAsync(int id)
    {
        return (await _set.FirstOrDefaultAsync(entity => entity.Id == id).ConfigureAwait(false))!;
    }

    public async Task<IEnumerable<T>> GetAllAsync()
    {
        return await _set.AsNoTracking().OrderBy(entity => entity.Id)
            .ToListAsync().ConfigureAwait(false);
    }

    public async Task AddAsync(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        await _set.AddAsync(entity).ConfigureAwait(false);
    }

    public Task Update(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        _set.Update(entity);
        return Task.CompletedTask;
    }

    public Task Delete(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        _set.Remove(entity);
        return Task.CompletedTask;
    }

    public async Task<T?> FindByPublicIdAsync(Guid publicId)
    {
        return await _set.FirstOrDefaultAsync(entity => entity.PublicId == publicId).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<T>> ListAllAsync()
    {
        var items = await _set.AsNoTracking().OrderBy(entity => entity.Id).ToListAsync().ConfigureAwait(false);
        return items;
    }

    public async Task<IReadOnlyList<T>> ListPageAsync(int page, int amount)
    {
        var items = await _set.AsNoTracking()
            .OrderBy(entity => entity.Id)
            .Skip((page - 1) * amount)
            .Take(amount)
            .ToListAsync().ConfigureAwait(false);

        return items;
    }

    public async Task<int> CountAsync()
    {
        return await _set.CountAsync().ConfigureAwait(false);
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await _set.AnyAsync(entity => entity.Id == id).ConfigureAwait(false);
    }

    public Task<int> SaveChangesAsync()
    {
        return _context.SaveChangesAsync();
    }

    public IQueryable<T> Query()
    {
        return _set;
    }
}
