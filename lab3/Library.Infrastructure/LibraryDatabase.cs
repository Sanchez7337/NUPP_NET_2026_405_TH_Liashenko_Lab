namespace Library.Infrastructure;

/// <summary>
/// Де лежить файл SQLite. Проєкт lab3 містить папку database/, тож шлях
/// однаковий і для консолі (bin/Debug/net10.0), і для dotnet ef.
/// </summary>
public static class LibraryDatabase
{
    public const string FolderName = "database";
    public const string FileName = "library.db";

    public static string DatabaseFile { get; set; } = Resolve();

    public static string ConnectionString => $"Data Source={DatabaseFile}";

    public static string Resolve()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Library.slnx")))
        {
            directory = directory.Parent;
        }

        var root = directory?.FullName ?? AppContext.BaseDirectory;
        return Path.Combine(root, FolderName, FileName);
    }

    public static void EnsureFolder(string file)
    {
        var folder = Path.GetDirectoryName(file);

        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }
    }
}
