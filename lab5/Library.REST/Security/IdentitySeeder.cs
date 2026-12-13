using Library.Infrastructure.Models;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Library.REST.Security;

/// <summary>
/// Наповнює Identity таблиці роллями та трьома демонстраційними обліковими записами,
/// щоб результат запитів у звіті можна було повторити без ручної підготовки бази.
/// </summary>
public static class IdentitySeeder
{
    private static readonly (string Email, string FullName, string Password, string Role)[] Accounts =
    [
        ("admin@library.dp.ua", "Адміністратор Бібліотеки", "Admin123!", Roles.Admin),
        ("librarian@library.dp.ua", "Бібліотекарка Ляшенко", "Librarian123!", Roles.Librarian),
        ("reader@library.dp.ua", "Читачка Петрівка", "Reader123!", Roles.Reader)
    ];

    public static async Task SeedAsync(UserManager<UserModel> users, RoleManager<IdentityRole> roles,
        IDbRepository<ReaderModel> readers, ILogger logger)
    {
        foreach (var role in Roles.All)
        {
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Role {Role} створено", role);
            }
        }

        foreach (var (email, fullName, password, role) in Accounts)
        {
            if (await users.FindByEmailAsync(email) is not null)
            {
                continue;
            }

            var user = new UserModel { UserName = email, Email = email, FullName = fullName };
            var created = await users.CreateAsync(user, password);

            if (!created.Succeeded)
            {
                throw new InvalidOperationException($"Не вдалося створити {email}: {string.Join("; ", created.Errors.Select(error => error.Description))}");
            }

            await users.AddToRoleAsync(user, role);

            var reader = await readers.Query().FirstOrDefaultAsync(item => item.Email == email);

            if (reader is null)
            {
                reader = new ReaderModel { FullName = fullName, Email = email, BorrowedBooksCount = 0 };
                await readers.AddAsync(reader);
                await readers.SaveChangesAsync();
            }

            user.ReaderId = reader.Id;
            await users.UpdateAsync(user);

            logger.LogInformation("Обліковий запис {Email} створено з роллю {Role}", email, role);
        }
    }
}
