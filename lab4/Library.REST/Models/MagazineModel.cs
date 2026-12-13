using System.ComponentModel.DataAnnotations;

namespace Library.REST.Models;

/// <summary>Журнал у відповіді API.</summary>
public class MagazineModel
{
    public Guid Id { get; set; }

    public string Title { get; set; } = string.Empty;

    public int PublicationYear { get; set; }

    public int IssueNumber { get; set; }

    public bool IsAvailable { get; set; }
}

/// <summary>Тіло для POST і PUT: без Id, із номером випуску замість службових полів.</summary>
public class MagazineWriteModel
{
    [Required(ErrorMessage = "Назва журналу обов'язкова")]
    [StringLength(160, MinimumLength = 2, ErrorMessage = "Назва має бути від 2 до 160 символів")]
    public string Title { get; set; } = string.Empty;

    [Range(1600, 2100, ErrorMessage = "Рік видання має бути у межах 1600-2100")]
    public int PublicationYear { get; set; }

    [Range(1, 4000, ErrorMessage = "Номер випуску має бути від 1 до 4000")]
    public int IssueNumber { get; set; }

    public bool IsAvailable { get; set; } = true;
}
