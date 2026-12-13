using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Library.Infrastructure;

/// <summary>
/// Клас лише для командам dotnet ef: міграції створюються поза консоллю,
/// тому контекст потрібно вміти побудувати без проєкту-запуску.
/// </summary>
public class LibraryContextFactory : IDesignTimeDbContextFactory<LibraryContext>
{
    public LibraryContext CreateDbContext(string[] args)
    {
        LibraryDatabase.EnsureFolder(LibraryDatabase.DatabaseFile);

        var options = new DbContextOptionsBuilder<LibraryContext>()
            .UseSqlite(LibraryDatabase.ConnectionString)
            .Options;

        return new LibraryContext(options);
    }
}
