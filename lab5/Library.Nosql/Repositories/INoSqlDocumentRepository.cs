using System.Linq.Expressions;
using Library.Nosql.Documents;

namespace Library.Nosql.Repositories;

/// <summary>Розширення репозиторію, потрібне для пагінації, лічильника та індексів.</summary>
public interface INoSqlDocumentRepository<T> : INoSqlRepository<T> where T : class, INoSqlDocument
{
    Task<T?> FindByPublicIdAsync(Guid publicId);

    Task<long> CountAsync();

    IReadOnlyList<T> ListAll();

    IReadOnlyList<T> Page(int page, int amount);

    IReadOnlyList<T> Where(Expression<Func<T, bool>> predicate);

    void EnsureIndex<TKey>(Expression<Func<T, TKey>> selector, string name, bool unique = false);
}
