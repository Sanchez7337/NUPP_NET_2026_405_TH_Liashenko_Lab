using System.Linq.Expressions;
using System.Reflection;
using Library.Nosql.Documents;
using LiteDB;

namespace Library.Nosql.Repositories;

/// <summary>
/// Репозиторій поверх LiteDB. У рушія немає асинхронного API, тому методи
/// повертають уже завершені Task — інтерфейс залишається спільним із реляційною частиною.
/// </summary>
public sealed class LiteRepository<T> : INoSqlDocumentRepository<T>, IDisposable where T : class, INoSqlDocument
{
    private readonly LiteDatabase _database;
    private readonly ILiteCollection<T> _collection;
    private readonly object _gate = new();

    public LiteRepository(LiteDatabase database, string? collectionName = null)
    {
        ArgumentNullException.ThrowIfNull(database);

        _database = database;
        _collection = collectionName is null ? database.GetCollection<T>() : database.GetCollection<T>(collectionName);
    }

    public string CollectionName => _collection.Name;

    public LiteDatabase Database => _database;

    public ILiteCollection<T> Collection => _collection;

    public Task<T> GetByIdAsync(int id)
    {
        lock (_gate)
        {
            return Task.FromResult(_collection.FindById(id)!);
        }
    }

    public Task<IEnumerable<T>> GetAllAsync()
    {
        lock (_gate)
        {
            return Task.FromResult<IEnumerable<T>>(_collection.FindAll().ToList());
        }
    }

    public Task AddAsync(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        lock (_gate)
        {
            _collection.Insert(entity);
        }

        return Task.CompletedTask;
    }

    public Task Update(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        lock (_gate)
        {
            _collection.Update(entity);
        }

        return Task.CompletedTask;
    }

    public Task Delete(T entity)
    {
        ArgumentNullException.ThrowIfNull(entity);

        lock (_gate)
        {
            _collection.Delete(entity.Id);
        }

        return Task.CompletedTask;
    }

    public Task<T?> FindByPublicIdAsync(Guid publicId)
    {
        lock (_gate)
        {
            return Task.FromResult<T?>(_collection.FindOne(document => document.PublicId == publicId));
        }
    }

    public Task<long> CountAsync()
    {
        lock (_gate)
        {
            return Task.FromResult(_collection.LongCount());
        }
    }

    public IReadOnlyList<T> ListAll()
    {
        lock (_gate)
        {
            return _collection.FindAll().ToList();
        }
    }

    public IReadOnlyList<T> Page(int page, int amount)
    {
        if (page < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(page), "Нумерація сторінок починається з 1.");
        }

        if (amount < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Розмір сторінки має бути додатним.");
        }

        lock (_gate)
        {
            return _collection.Find(document => document.Id > 0, (page - 1) * amount, amount).ToList();
        }
    }

    public IReadOnlyList<T> Where(Expression<Func<T, bool>> predicate)
    {
        lock (_gate)
        {
            return _collection.Find(predicate).ToList();
        }
    }

    public void EnsureIndex<TKey>(Expression<Func<T, TKey>> selector, string name, bool unique = false)
    {
        var path = FieldPath(selector);

        lock (_gate)
        {
            _collection.EnsureIndex(name, path, unique);
        }
    }

    // LiteDB шукає індекси за шляхом у документі, тому lambda переводжу в "$.Властивість"
    private static string FieldPath<TKey>(Expression<Func<T, TKey>> selector)
    {
        var body = selector.Body is UnaryExpression cast ? cast.Operand : selector.Body;

        if (body is not MemberExpression member)
        {
            throw new ArgumentException("Селектор має вказувати на властивість документа.", nameof(selector));
        }

        var field = member.Member.GetCustomAttribute<BsonFieldAttribute>();

        return "$." + (field?.Name ?? member.Member.Name);
    }

    public void Dispose()
    {
        _database.Dispose();
    }
}
