namespace Library.Nosql.Documents;

/// <summary>
/// Вкладений документ: у нереляційній базі автор живe всередині книги,
/// тому для списку книг з авторами не потрібен жоден JOIN.
/// </summary>
public class AuthorInfo
{
    public string FullName { get; set; } = string.Empty;

    public string Country { get; set; } = string.Empty;

    public int BirthYear { get; set; }
}
