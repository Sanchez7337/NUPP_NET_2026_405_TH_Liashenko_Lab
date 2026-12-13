using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class AuthorModel : IEntity, ICreateNew<AuthorModel>
{
    public int Id { get; set; }

    public Guid PublicId { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public int BirthYear { get; set; }

    // зв'язок один-до-одного: Author <-> AuthorProfile (спільний первинний ключ)
    public AuthorProfileModel? Profile { get; set; }

    public ICollection<BookModel> Books { get; set; } = [];

    public static AuthorModel CreateNew()
    {
        return new AuthorModel
        {
            FullName = RandomData.FullName(),
            Country = RandomData.Country(),
            BirthYear = RandomData.Int(1800, 2000)
        };
    }
}
