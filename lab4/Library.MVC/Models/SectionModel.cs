namespace Library.MVC.Models;

/// <summary>Розділ сайту для головної сторінки: назва, контролер і кількість записів у базі.</summary>
public record SectionModel(string Title, string Controller, int Count, string Description);
