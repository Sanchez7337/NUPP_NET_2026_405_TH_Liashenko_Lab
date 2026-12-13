using Library.Nosql.Documents;
using Library.Nosql.Repositories;
using LiteDB;

namespace Library.Nosql;

/// <summary>Володіє відкритим файлом LiteDB і репозиторіями над колекціями.</summary>
public sealed class NoSqlLibrary : IDisposable
{
    private readonly LiteDatabase _database;

    public NoSqlLibrary(string? databaseFile = null)
    {
        _database = NoSqlStore.Open(databaseFile);

        Books = new LiteRepository<BookDocument>(_database, NoSqlStore.Collections.Books);
        Readers = new LiteRepository<ReaderDocument>(_database, NoSqlStore.Collections.Readers);
    }

    public LiteRepository<BookDocument> Books { get; }

    public LiteRepository<ReaderDocument> Readers { get; }

    public LiteDatabase Database => _database;

    public string DatabaseFile => NoSqlStore.DatabaseFile;

    public IEnumerable<string> CollectionNames => _database.GetCollectionNames();

    public void Dispose()
    {
        _database.Dispose();
    }
}
