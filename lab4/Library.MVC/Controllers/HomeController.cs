using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Library.Infrastructure;
using Library.MVC.Models;

namespace Library.MVC.Controllers;

public class HomeController : Controller
{
    private readonly LibraryContext _context;

    public HomeController(LibraryContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var sections = new List<SectionModel>
        {
            new("Книги", "Books", await _context.Books.CountAsync(),
                "зв'язок 1:N з авторами та N:M з читачами через BorrowRecords"),
            new("Автори", "Authors", await _context.Authors.CountAsync(),
                "1:N до книг і 1:1 до профілю AuthorProfiles"),
            new("Читачі", "Readers", await _context.Readers.CountAsync(),
                "N:M з книгами; поле BorrowedBooksCount має CHECK 0..100"),
            new("Журнали", "Magazines", await _context.Magazines.CountAsync(),
                "власне поле IssueNumber та зв'язок N:M з категоріями"),
            new("Категорії", "Categories", await _context.Categories.CountAsync(),
                "довідник з унікальним індексом за назвою"),
        };

        return View(sections);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
