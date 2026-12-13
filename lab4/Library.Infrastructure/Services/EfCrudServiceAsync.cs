using Library.Infrastructure.Models;
using Library.Infrastructure.Repositories;
using Library.Common.Services;
using Microsoft.Data.Sqlite;

namespace Library.Infrastructure.Services;

/// <summary>
/// Асинхронний CRUD-сервіс, який зберігає дані не в пам'яті, а через репозиторій у базі даних.
/// Create/Update/Remove лише готують зміни в контексті EF, а SaveAsync() записує їх одним транзакційним викликом.
/// </summary>
public sealed class EfCrudServiceAsync<T> : ICrudServiceAsync<T>, IDisposable, IAsyncDisposable where T : class, IEntity
{
    private readonly IDbRepository<T> _repository;

    // DbContext не є потокобезпечним: усі звернення до репозиторію йдуть через чергу
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly HashSet<Guid> _pending = [];
    private long _operations;

    public EfCrudServiceAsync(IDbRepository<T> repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    public string StorageDescription => "Entity Framework Core / SQLite (через IRepository)";

    public int Count
    {
        get
        {
            var count = _repository.CountAsync().GetAwaiter().GetResult();
            return count;
        }
    }

    public long Operations => Interlocked.Read(ref _operations);

    public DateTime? LastSavedAt { get; private set; }

    public string? LastSaveError { get; private set; }

    /// <summary>Скільки рядків фізично змінив останній SaveAsync.</summary>
    public int RowsWritten { get; private set; }

    public async Task<bool> CreateAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.PublicId == Guid.Empty)
        {
            element.PublicId = Guid.NewGuid();
        }

        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            if (_pending.Contains(element.PublicId) || await _repository.FindByPublicIdAsync(element.PublicId).ConfigureAwait(false) is not null)
            {
                return false;
            }

            await _repository.AddAsync(element).ConfigureAwait(false);

            _pending.Add(element.PublicId);
            Interlocked.Increment(ref _operations);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<T> ReadAsync(Guid id)
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            return (await _repository.FindByPublicIdAsync(id).ConfigureAwait(false))!;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IEnumerable<T>> ReadAllAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            return await _repository.ListAllAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IEnumerable<T>> ReadAllAsync(int page, int amount)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Нумерація сторінок починається з 1.");
        }

        if (amount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Розмір сторінки має бути додатним.");
        }

        if ((long)(page - 1) * amount > int.MaxValue)
        {
            throw new OverflowException("Занадто велике зміщення для пагінації.");
        }

        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            return await _repository.ListPageAsync(page, amount).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> UpdateAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            var tracked = await _repository.FindByPublicIdAsync(element.PublicId).ConfigureAwait(false);

            if (tracked is null)
            {
                return false;
            }

            await _repository.Update(element).ConfigureAwait(false);
            Interlocked.Increment(ref _operations);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> RemoveAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            var tracked = await _repository.FindByPublicIdAsync(element.PublicId).ConfigureAwait(false);

            if (tracked is null)
            {
                return false;
            }

            await _repository.Delete(tracked).ConfigureAwait(false);
            _pending.Remove(element.PublicId);
            Interlocked.Increment(ref _operations);
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> SaveAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            var written = await _repository.SaveChangesAsync().ConfigureAwait(false);

            _pending.Clear();
            LastSavedAt = DateTime.Now;
            LastSaveError = null;
            RowsWritten = written;
            Interlocked.Increment(ref _operations);
            return true;
        }
        catch (Exception exception) when (exception is SqliteException or IOException or UnauthorizedAccessException)
        {
            LastSaveError = exception.Message;
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    // IEnumerable<T> залишився з lab2: перебирання сервісу читає всю таблицю одним запитом
    public IEnumerator<T> GetEnumerator()
    {
        return ((IEnumerable<T>)ListAll()).GetEnumerator();
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    public IReadOnlyList<T> ListAll()
    {
        return ListAllAsync().GetAwaiter().GetResult();
    }

    private async Task<IReadOnlyList<T>> ListAllAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);

        try
        {
            return await _repository.ListAllAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _gate.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
