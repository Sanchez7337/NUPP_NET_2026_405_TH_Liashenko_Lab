using Library.Common.Models;
using Library.Common.Services;

namespace Library.Tests;

public abstract class TestStorageBase
{
    [TestInitialize]
    public void CreateStorage()
    {
        Root = Path.Combine(Path.GetTempPath(), "library-lab2-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    protected string Root { get; private set; } = string.Empty;

    protected string For(string fileName) => Path.Combine(Root, fileName);

    protected CrudServiceAsync<T> NewService<T>(string fileName)
        where T : class, IIdentifiable
        => new(For(fileName));

    [TestCleanup]
    public void DeleteStorage()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}
