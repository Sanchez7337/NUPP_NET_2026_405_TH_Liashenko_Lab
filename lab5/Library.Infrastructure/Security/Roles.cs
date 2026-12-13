namespace Library.Infrastructure.Security;

/// <summary>Три ролі застосунку. Зберігаються в AspNetRoles і потрапляють у JWT-токен у вигляді клам role.</summary>
public static class Roles
{
    /// <summary>Звичайний читач: бронює й повертає книги.</summary>
    public const string Reader = "Reader";

    /// <summary>Бібліотекар: створює й редагує книги та журнали.</summary>
    public const string Librarian = "Librarian";

    /// <summary>Адміністратор: видаляє записи та призначає ролі.</summary>
    public const string Admin = "Admin";

    public static readonly string[] All = [Reader, Librarian, Admin];
}
