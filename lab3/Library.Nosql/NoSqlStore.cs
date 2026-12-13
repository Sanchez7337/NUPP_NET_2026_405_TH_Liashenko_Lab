using LiteDB;

namespace Library.Nosql;

/// <summary>
/// Файл нереляційної бази. LiteDB — вбудований документний рушій, сервер не потрібен.
/// </summary>
public static class NoSqlStore
{
    public const string FileName = "library-nosql.db";

    public static string DatabaseFile { get; set; } = Resolve();

    public static string ConnectionString => $"filename={DatabaseFile}";

    public static string Resolve()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Library.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? AppContext.BaseDirectory;
        return Path.Combine(root, "database", FileName);
    }

    public static LiteDatabase Open(string? file = null)
    {
        var path = file ?? DatabaseFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return new LiteDatabase($"filename={path};connection=shared");
    }

    public static class Collections
    {
        public const string Books = "books";
        public const string Readers = "readers";
    }
}
