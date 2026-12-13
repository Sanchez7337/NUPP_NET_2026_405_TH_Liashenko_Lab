using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Library.Infrastructure.Models;
using Microsoft.IdentityModel.Tokens;

namespace Library.REST.Security;

/// <summary>Вигляд виданого токена: сам JWT і час, до якого він придатний.</summary>
public sealed record IssuedToken(string Value, DateTime ExpiresAt);

public interface ITokenService
{
    IssuedToken CreateToken(UserModel user, IEnumerable<string> roles);
}

/// <summary>
/// Випуск JWT підписом HMAC-SHA256. Ключ береться з налаштувань (Jwt:Key),
/// тож у репозиторій не потрапляє жодного секрету: локально це user-secrets,
/// у розгорнутому застосунку — змінна середовища Jwt__Key.
/// </summary>
public sealed class TokenService : ITokenService
{
    private readonly SymmetricSecurityKey _key;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly TimeSpan _lifetime;

    public TokenService(IConfiguration configuration)
    {
        _key = JwtSettings.SigningKey(configuration);
        _issuer = configuration["Jwt:Issuer"] ?? "Library.REST";
        _audience = configuration["Jwt:Audience"] ?? "Library.Clients";
        _lifetime = TimeSpan.FromMinutes(configuration.GetValue<int?>("Jwt:ExpiresMinutes") ?? 60);
    }

    public IssuedToken CreateToken(UserModel user, IEnumerable<string> roles)
    {
        var expires = DateTime.UtcNow.Add(_lifetime);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            // Дублюю NameIdentifier: у JWT-месенджера вимкнено MapInboundClaims, тож
            // коротке ім'я "sub" саме по собі не стає стандартною кламою ідентифікатора.
            new(ClaimTypes.NameIdentifier, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Name, user.FullName),
            new("publicId", user.PublicId.ToString())
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: new SigningCredentials(_key, SecurityAlgorithms.HmacSha256));

        return new IssuedToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
