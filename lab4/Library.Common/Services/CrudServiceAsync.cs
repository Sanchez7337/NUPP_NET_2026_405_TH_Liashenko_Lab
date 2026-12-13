using System.Collections;
using System.Collections.Concurrent;
using System.Text.Json;
using Library.Common.Models;

namespace Library.Common.Services;

public class CrudServiceAsync<T> : ICrudServiceAsync<T>, IDisposable
    where T : class, IIdentifiable
{
    // Thread-safe колекція: внутрішні словникові операції атомарні
    private readonly ConcurrentDictionary<Guid, T> _items = new();

    // Бінарний семафор: у файл пише лише один потік одночасно
    private readonly SemaphoreSlim _fileGate = new(1, 1);

    // lock: два пов'язані поля стану збереження оновлюються як єдине ціле
    private readonly object _saveStateGate = new();

    private long _operations;

    public string FilePath { get; }

    public JsonSerializerOptions SerializerOptions { get; } = new() { WriteIndented = true };

    public int Count => _items.Count;

    public long Operations => Interlocked.Read(ref _operations);

    public DateTime? LastSavedAt { get; private set; }

    public string? LastSaveError { get; private set; }

    public CrudServiceAsync(string filePath)
    {
        FilePath = string.IsNullOrWhiteSpace(filePath)
            ? throw new ArgumentException("Шлях до файла не задано.", nameof(filePath))
            : Path.GetFullPath(filePath);
    }

    // Пам'ять уже оновлена атомарно, тому Task повертається завершеним; справжня асинхронність — у SaveAsync (IO)
    public Task<bool> CreateAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        if (element.Id == Guid.Empty)
        {
            element.Id = Guid.NewGuid();
        }

        var created = _items.TryAdd(element.Id, element);

        if (created)
        {
            Interlocked.Increment(ref _operations);
        }

        return Task.FromResult(created);
    }

    public Task<T> ReadAsync(Guid id)
    {
        return Task.FromResult(_items.TryGetValue(id, out var element) ? element : default!);
    }

    public Task<IEnumerable<T>> ReadAllAsync()
    {
        return Task.FromResult<IEnumerable<T>>(Snapshot());
    }

    public async Task<IEnumerable<T>> ReadAllAsync(int page, int amount)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Нумерація сторінок починається з 1.");
        }

        if (amount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Кількість елементів має бути додатною.");
        }

        await Task.Yield();

        var snapshot = Snapshot();
        var offset = (long)(page - 1) * amount;

        if (offset >= snapshot.Length)
        {
            return Array.Empty<T>();
        }

        return snapshot.Skip((int)offset).Take(amount);
    }

    public Task<bool> UpdateAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        var updated = _items.TryGetValue(element.Id, out var current)
            && _items.TryUpdate(element.Id, element, current);

        if (updated)
        {
            Interlocked.Increment(ref _operations);
        }

        return Task.FromResult(updated);
    }

    public Task<bool> RemoveAsync(T element)
    {
        ArgumentNullException.ThrowIfNull(element);

        var removed = _items.TryRemove(element.Id, out _);

        if (removed)
        {
            Interlocked.Increment(ref _operations);
        }

        return Task.FromResult(removed);
    }

    public async Task<bool> SaveAsync()
    {
        await _fileGate.WaitAsync().ConfigureAwait(false);

        try
        {
            var directory = Path.GetDirectoryName(FilePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            await using var stream = new FileStream(
                FilePath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.Asynchronous);

            await JsonSerializer
                .SerializeAsync(stream, Snapshot(), SerializerOptions)
                .ConfigureAwait(false);

            lock (_saveStateGate)
            {
                LastSavedAt = DateTime.Now;
                LastSaveError = null;
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            lock (_saveStateGate)
            {
                LastSaveError = exception.Message;
            }

            return false;
        }
        finally
        {
            _fileGate.Release();
        }
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Snapshot()).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Dispose()
    {
        _fileGate.Dispose();
        GC.SuppressFinalize(this);
    }

    // Сортування за Id тримає межі сторінок стабільними, поки колекція змінюється з інших потоків
    private T[] Snapshot() => _items.Values.OrderBy(item => item.Id).ToArray();
}
