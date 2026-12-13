using Library.Common.Data;

namespace Library.Infrastructure.Models;

/// <summary>Залежна сторона зв'язку один-до-одного: первинний ключ є одночасно зовнішнім.</summary>
public class AuthorProfileModel : IEntity
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string Bio { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public short BooksInPrint { get; set; }

    public AuthorModel? Author { get; set; }

    public static string BioFor(string fullName) => $"{fullName} — автор {RandomData.Int(2, 34)} видань, праці переважно з галузі «{RandomData.Category()}».";
}
