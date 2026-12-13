using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace Library.Infrastructure.Models;

/// <summary>
/// Користувач REST API. Наслідується від IdentityUser, тож таблиця AspNetUsers
/// приносить хеш пароля, електронну пошту, телефон і зв'язки з ролями.
/// Додані лише три власні поля: ПІБ, публічний GUID-ключ і дата реєстрації.
/// </summary>
public class UserModel : IdentityUser
{
    [Required(ErrorMessage = "Вкажіть ПІБ користувача.")]
    [StringLength(80, ErrorMessage = "Не більше 80 символів.")]
    public string FullName { get; set; } = string.Empty;

    /// <summary>Публічний ключ у форматі GUID — так само, як в інших сутностях домену.</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();

    public DateTime RegisteredAt { get; set; } = DateTime.Now;

    /// <summary>Запис читача, прив'язаний до облікового запису; саме ним оперує бронювання книг.</summary>
    public int? ReaderId { get; set; }

    public ReaderModel? Reader { get; set; }
}
