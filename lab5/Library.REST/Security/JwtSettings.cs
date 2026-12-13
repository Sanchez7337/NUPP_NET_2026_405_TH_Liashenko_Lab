using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Library.REST.Security;

/// <summary>
/// Читає налаштування JWT і одразу падає, якщо ключа немає або він закороткий.
/// Краще не запуститися з ясною помилкою, ніж підписувати токени слабким ключем.
/// </summary>
public static class JwtSettings
{
    public const string SectionName = "Jwt";

    public static SymmetricSecurityKey SigningKey(IConfiguration configuration)
    {
        var secret = configuration[$"{SectionName}:Key"];

        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException(
                "Налаштування Jwt:Key порожнє. Локально: dotnet user-secrets set \"Jwt:Key\" \"<не менше 32 символів>\" " +
                "у проєкті Library.REST. Для розгортання: змінна середовища Jwt__Key.");
        }

        if (Encoding.UTF8.GetByteCount(secret) < 32)
        {
            throw new InvalidOperationException("Jwt:Key занадто короткий: для HMAC-SHA256 потрібно не менше 32 байтів.");
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }
}
