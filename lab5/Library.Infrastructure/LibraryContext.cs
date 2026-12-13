using Library.Infrastructure.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Library.Infrastructure;

/// <summary>
/// Схема бази даних «Бібліотека»: описана повністю через Fluent API
/// (таблиці, ключі, індекси, перевірки та всі три види зв'язків).
/// Нащадок IdentityDbContext&lt;UserModel&gt; — тож контекст сам приєднує
/// таблиці ASP.NET Core Identity (AspNetUsers, AspNetRoles, AspNetUserRoles і решту).
/// </summary>
public class LibraryContext : IdentityDbContext<UserModel>
{
    public LibraryContext(DbContextOptions<LibraryContext> options)
        : base(options)
    {
    }

    public DbSet<LibraryItemModel> LibraryItems => Set<LibraryItemModel>();

    public DbSet<BookModel> Books => Set<BookModel>();

    public DbSet<MagazineModel> Magazines => Set<MagazineModel>();

    public DbSet<AuthorModel> Authors => Set<AuthorModel>();

    public DbSet<AuthorProfileModel> AuthorProfiles => Set<AuthorProfileModel>();

    public DbSet<ReaderModel> Readers => Set<ReaderModel>();

    public DbSet<BorrowRecordModel> BorrowRecords => Set<BorrowRecordModel>();

    public DbSet<CategoryModel> Categories => Set<CategoryModel>();

    public static LibraryContext Create(Action<string>? sqlLogger = null)
    {
        return CreateForFile(LibraryDatabase.DatabaseFile, sqlLogger);
    }

    public static LibraryContext CreateForFile(string databaseFile, Action<string>? sqlLogger = null)
    {
        LibraryDatabase.EnsureFolder(databaseFile);

        var builder = new DbContextOptionsBuilder<LibraryContext>()
            .UseSqlite($"Data Source={databaseFile}");

        if (sqlLogger is not null)
        {
            builder.LogTo(message => sqlLogger(message), Microsoft.Extensions.Logging.LogLevel.Information);
        }

        return new LibraryContext(builder.Options);
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (optionsBuilder.IsConfigured)
        {
            return;
        }

        LibraryDatabase.EnsureFolder(LibraryDatabase.DatabaseFile);
        optionsBuilder.UseSqlite(LibraryDatabase.ConnectionString);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Службові таблиці Identity (AspNetUsers, AspNetRoles, AspNetUserRoles, ...)
        // описує базовий клас — без base.OnModelCreating вони не з'являться в схемі.
        base.OnModelCreating(modelBuilder);

        ConfigureUser(modelBuilder);
        ConfigureLibraryItem(modelBuilder);
        ConfigureBook(modelBuilder);
        ConfigureMagazine(modelBuilder);
        ConfigureAuthor(modelBuilder);
        ConfigureReader(modelBuilder);
        ConfigureBorrowRecord(modelBuilder);
        ConfigureCategory(modelBuilder);
    }

    // Власні поля користувача: IdentityUser дає пошту, пароль і телефон, а тут — ПІБ,
    // публічний ключ та зв'язок із записом читача.
    private static void ConfigureUser(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserModel>(user =>
        {
            user.Property(u => u.FullName).IsRequired().HasMaxLength(80);
            user.HasIndex(u => u.PublicId).IsUnique().HasDatabaseName("IX_Users_PublicId");

            user.HasOne(u => u.Reader)
                .WithOne()
                .HasForeignKey<UserModel>(u => u.ReaderId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    // Наслідування: Table-per-Type — базова таблиця + окрема таблиця на кожен нащадок
    private static void ConfigureLibraryItem(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LibraryItemModel>(item =>
        {
            item.ToTable("LibraryItems", table => table.HasCheckConstraint(
                "CK_LibraryItems_PublicationYear",
                "\"PublicationYear\" BETWEEN 1600 AND 2100"));

            item.HasKey(i => i.Id);
            item.Property(i => i.Title).IsRequired().HasMaxLength(160);
            item.Property(i => i.IsAvailable).HasDefaultValue(true);
            item.HasIndex(i => i.PublicId).IsUnique().HasDatabaseName("IX_LibraryItems_PublicId");
            item.HasIndex(i => i.PublicationYear).HasDatabaseName("IX_LibraryItems_PublicationYear");
        });
    }

    private static void ConfigureBook(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookModel>(book =>
        {
            book.ToTable("Books", table => table.HasCheckConstraint(
                "CK_Books_PageCount",
                "\"PageCount\" BETWEEN 1 AND 20000"));

            book.Property(b => b.AuthorName).IsRequired().HasMaxLength(80);
            book.Property(b => b.Isbn).IsRequired().HasMaxLength(20);
            book.HasIndex(b => b.Isbn).IsUnique().HasDatabaseName("IX_Books_Isbn");

            // один-до-багатьох: Author -> Books
            book.HasOne(b => b.Author)
                .WithMany(author => author.Books)
                .HasForeignKey(b => b.AuthorId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }

    private static void ConfigureMagazine(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<MagazineModel>(magazine =>
        {
            magazine.ToTable("Magazines", table => table.HasCheckConstraint(
                "CK_Magazines_IssueNumber",
                "\"IssueNumber\" BETWEEN 1 AND 4000"));

            // багато-до-багатьох: Magazine <-> Category через таблицю-в'язку MagazineCategories
            magazine.HasMany(m => m.Categories)
                .WithMany(c => c.Magazines)
                .UsingEntity<Dictionary<string, object>>(
                    "MagazineCategory",
                    join => join.HasOne<CategoryModel>().WithMany().HasForeignKey("CategoryId"),
                    join => join.HasOne<MagazineModel>().WithMany().HasForeignKey("MagazineId"),
                    join =>
                    {
                        join.HasKey("MagazineId", "CategoryId");
                        join.ToTable("MagazineCategories");
                    });
        });
    }

    private static void ConfigureAuthor(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AuthorModel>(author =>
        {
            author.ToTable("Authors", table => table.HasCheckConstraint(
                "CK_Authors_BirthYear",
                "\"BirthYear\" BETWEEN 1600 AND 2026"));

            author.Property(a => a.FullName).IsRequired().HasMaxLength(80);
            author.Property(a => a.Country).IsRequired().HasMaxLength(40);
            author.HasIndex(a => a.Country).HasDatabaseName("IX_Authors_Country");
            author.HasIndex(a => a.PublicId).IsUnique().HasDatabaseName("IX_Authors_PublicId");
        });

        // один-до-одного: Author <-> AuthorProfile, первинний ключ залежної таблиці є зовнішнім
        modelBuilder.Entity<AuthorProfileModel>(profile =>
        {
            profile.ToTable("AuthorProfiles");
            profile.HasKey(p => p.Id);
            profile.Property(p => p.Id).ValueGeneratedNever();
            profile.Property(p => p.Bio).HasMaxLength(400);
            profile.Property(p => p.Email).HasMaxLength(120);

            profile.HasOne(p => p.Author)
                .WithOne(a => a.Profile)
                .HasForeignKey<AuthorProfileModel>(p => p.Id)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureReader(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReaderModel>(reader =>
        {
            reader.ToTable("Readers", table => table.HasCheckConstraint(
                "CK_Readers_BorrowedBooksCount",
                "\"BorrowedBooksCount\" BETWEEN 0 AND 100"));

            reader.Property(r => r.FullName).IsRequired().HasMaxLength(80);
            reader.Property(r => r.Email).IsRequired().HasMaxLength(120);
            reader.HasIndex(r => r.Email).HasDatabaseName("IX_Readers_Email");
            reader.HasIndex(r => r.PublicId).IsUnique().HasDatabaseName("IX_Readers_PublicId");
        });
    }

    // Таблиця-в'язка з власними полями: Reader <-> Book
    private static void ConfigureBorrowRecord(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BorrowRecordModel>(borrow =>
        {
            borrow.ToTable("BorrowRecords");

            // Унікальність серед активних видач: повернену книгу той самий читач може
            // взяти знову, а повна історія лишається в таблиці BorrowRecords.
            borrow.HasIndex(b => new { b.ReaderId, b.BookId }).IsUnique()
                .HasDatabaseName("IX_BorrowRecords_Reader_Book")
                .HasFilter("\"ReturnedAt\" IS NULL");

            borrow.HasIndex(b => b.BorrowedAt).HasDatabaseName("IX_BorrowRecords_BorrowedAt");

            borrow.HasOne(b => b.Reader)
                .WithMany(r => r.Borrows)
                .HasForeignKey(b => b.ReaderId)
                .OnDelete(DeleteBehavior.Cascade);

            borrow.HasOne(b => b.Book)
                .WithMany(b => b.Borrows)
                .HasForeignKey(b => b.BookId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static void ConfigureCategory(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CategoryModel>(category =>
        {
            category.ToTable("Categories");
            category.Property(c => c.Name).IsRequired().HasMaxLength(40);
            category.HasIndex(c => c.Name).IsUnique().HasDatabaseName("IX_Categories_Name");
            category.HasIndex(c => c.PublicId).IsUnique().HasDatabaseName("IX_Categories_PublicId");
        });
    }
}
