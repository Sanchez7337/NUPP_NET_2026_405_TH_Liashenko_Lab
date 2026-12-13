using System.Security.Claims;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Security;
using Library.REST.Models;
using Library.REST.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>
/// Реєстрація та автентифікація поверх вбудованих служб ASP.NET Core Identity:
/// UserManager створює користувача, перевіряє пароль і тримає ролі, RoleManager — самі роли.
/// REST-ендпоінтів для JWT у Identity немає, тому токени видає <see cref="ITokenService"/>.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private readonly UserManager<Db.UserModel> _users;
    private readonly SignInManager<Db.UserModel> _signIn;
    private readonly RoleManager<IdentityRole> _roles;
    private readonly IDbRepository<Db.ReaderModel> _readers;
    private readonly ITokenService _tokens;

    public AuthController(UserManager<Db.UserModel> users, SignInManager<Db.UserModel> signIn,
        RoleManager<IdentityRole> roles, IDbRepository<Db.ReaderModel> readers, ITokenService tokens)
    {
        _users = users;
        _signIn = signIn;
        _roles = roles;
        _readers = readers;
        _tokens = tokens;
    }

    /// <summary>
    /// Реєстрація. Обліковий запис одразу отримує роль Reader і прив'язку до запису читача,
    /// тож щойно зареєстрований може одразу бронювати книги.
    /// </summary>
    [HttpPost("register")]
    [ProducesResponseType(typeof(AccountModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AccountModel>> Register(RegisterModel model)
    {
        if (await _users.FindByEmailAsync(model.Email) is not null)
        {
            return Problem($"Користувач із поштою {model.Email} уже зареєстрований",
                statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var user = new Db.UserModel { UserName = model.Email, Email = model.Email, FullName = model.FullName };
        var created = await _users.CreateAsync(user, model.Password);

        if (!created.Succeeded)
        {
            return Problem(string.Join("; ", created.Errors.Select(error => error.Description)),
                statusCode: StatusCodes.Status400BadRequest, title: "Пароль не відповідає Policy Identity");
        }

        var assigned = await _users.AddToRoleAsync(user, Roles.Reader);

        if (!assigned.Succeeded)
        {
            return Problem(string.Join("; ", assigned.Errors.Select(error => error.Description)),
                statusCode: StatusCodes.Status400BadRequest, title: "Не вдалося призначити роль");
        }

        var reader = await _readers.Query().FirstOrDefaultAsync(item => item.Email == model.Email);

        if (reader is null)
        {
            reader = new Db.ReaderModel { FullName = model.FullName, Email = model.Email, BorrowedBooksCount = 0 };
            await _readers.AddAsync(reader);
            await _readers.SaveChangesAsync();
        }

        user.ReaderId = reader.Id;
        await _users.UpdateAsync(user);

        return CreatedAtAction(nameof(CurrentAccount), await DescribeAsync(user));
    }

    /// <summary>Автентифікація: повертає JWT-токен, який далі йде в заголовку Authorization.</summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthTokenModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenModel>> Login(LoginModel model)
    {
        var user = await _users.FindByEmailAsync(model.Email);

        if (user is null)
        {
            return Problem("Неправильна пошта або пароль", statusCode: StatusCodes.Status401Unauthorized, title: "Не автентифіковано");
        }

        var checkedPassword = await _signIn.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);

        if (!checkedPassword.Succeeded)
        {
            return Problem(checkedPassword.IsLockedOut
                ? "Обліковий запис заблоковано після повторних невдалих спроб"
                : "Неправильна пошта або пароль",
                statusCode: StatusCodes.Status401Unauthorized, title: "Не автентифіковано");
        }

        var roles = await _users.GetRolesAsync(user);
        var issued = _tokens.CreateToken(user, roles);

        return Ok(new AuthTokenModel
        {
            AccessToken = issued.Value,
            ExpiresAt = issued.ExpiresAt,
            Email = user.Email ?? string.Empty,
            Roles = roles.ToList()
        });
    }

    /// <summary>Хто зараз викликає API — дані з токену, а не з тіла запиту.</summary>
    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType(typeof(AccountModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AccountModel>> CurrentAccount()
    {
        var user = await _users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty);

        return user is null
            ? Problem("Користувача з токену немає в базі", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено")
            : Ok(await DescribeAsync(user));
    }

    /// <summary>Список усіх облікових записів із ролями — лише для адміністратора.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpGet("users")]
    [ProducesResponseType(typeof(IEnumerable<AccountModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<AccountModel>>> GetAccounts()
    {
        var accounts = new List<AccountModel>();

        foreach (var user in await _users.Users.OrderBy(item => item.RegisteredAt).ToListAsync())
        {
            accounts.Add(await DescribeAsync(user));
        }

        return Ok(accounts);
    }

    /// <summary>Призначення роли іншому користувачу — лише для адміністратора.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("users/{id}/roles")]
    [ProducesResponseType(typeof(AccountModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountModel>> AssignRole(string id, RoleAssignmentModel model)
    {
        if (!await _roles.RoleExistsAsync(model.Role))
        {
            return Problem($"Ролі {model.Role} не існує; доступні: {string.Join(", ", Roles.All)}",
                statusCode: StatusCodes.Status400BadRequest, title: "Невірна роль");
        }

        var user = await _users.FindByIdAsync(id);

        if (user is null)
        {
            return Problem($"Користувача з Id {id} немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
        }

        if (await _users.IsInRoleAsync(user, model.Role))
        {
            return Problem($"У користувача {user.Email} уже є роль {model.Role}",
                statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var added = await _users.AddToRoleAsync(user, model.Role);

        if (!added.Succeeded)
        {
            return Problem(string.Join("; ", added.Errors.Select(error => error.Description)),
                statusCode: StatusCodes.Status400BadRequest, title: "Не вдалося призначити роль");
        }

        return Ok(await DescribeAsync(user));
    }

    private async Task<AccountModel> DescribeAsync(Db.UserModel user)
    {
        var roles = await _users.GetRolesAsync(user);

        return new AccountModel
        {
            Id = user.Id,
            PublicId = user.PublicId,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            RegisteredAt = user.RegisteredAt,
            Roles = roles.ToList()
        };
    }
}
