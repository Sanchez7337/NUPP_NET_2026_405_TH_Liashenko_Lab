using Library.Common.Data;
using Library.Common.Models;

namespace Library.Infrastructure.Models;

public class MagazineModel : LibraryItemModel, ICreateNew<MagazineModel>
{
    public int IssueNumber { get; set; }

    // зв'язок багато-до-багатьох: Magazine <-> Category
    public ICollection<CategoryModel> Categories { get; set; } = [];

    public static MagazineModel CreateNew()
    {
        return new MagazineModel
        {
            Title = RandomData.MagazineTitle(),
            PublicationYear = RandomData.Int(1970, 2026),
            IssueNumber = RandomData.Int(1, 520),
            IsAvailable = RandomData.Chance(0.85)
        };
    }
}
