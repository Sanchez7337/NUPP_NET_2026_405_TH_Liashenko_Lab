using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Тіло запиту на реєстрацію. Пароль далі перевіряє сам Identity за Policy пароля.</summary>
public class RegisterModel
{
    [Required(ErrorMessage = "Електронна пошта обов'язкова")]
    [EmailAddress(ErrorMessage = "Це не електронна адреса")]
    [StringLength(120, MinimumLength = 5, ErrorMessage = "Пошта має бути від 5 до 120 символів")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обов'язковий")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Пароль має бути не менше 8 символів")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "ПІБ обов'язкове")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "ПІБ має бути від 2 до 80 символів")]
    public string FullName { get; set; } = string.Empty;
}

/// <summary>Тіло запиту на автентифікацію.</summary>
public class LoginModel
{
    [Required(ErrorMessage = "Електронна пошта обов'язкова")]
    [EmailAddress(ErrorMessage = "Це не електронна адреса")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Пароль обов'язковий")]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Відповідь на успішну автентифікацію: токен і час, доки він придатний.</summary>
public class AuthTokenModel
{
    public string AccessToken { get; set; } = string.Empty;

    public string TokenType { get; set; } = "Bearer";

    public DateTime ExpiresAt { get; set; }

    public string Email { get; set; } = string.Empty;

    public IReadOnlyList<string> Roles { get; set; } = [];
}

/// <summary>Обліковий запис так, як його бачить клієнт: без хеша пароля та службових полів Identity.</summary>
public class AccountModel
{
    public string Id { get; set; } = string.Empty;

    public Guid PublicId { get; set; }

    public string Email { get; set; } = string.Empty;

    public string FullName { get; set; } = string.Empty;

    public DateTime RegisteredAt { get; set; }

    public IReadOnlyList<string> Roles { get; set; } = [];
}

/// <summary>Тіло запиту на призначення роли; доступ має лише адміністратор.</summary>
public class RoleAssignmentModel
{
    [Required(ErrorMessage = "Назва роли обов'язкова")]
    public string Role { get; set; } = string.Empty;
}
