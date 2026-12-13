using Library.Common.Services;
using Library.Infrastructure.Repositories;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>REST API для книг. Дані доступні лише через CRUD-сервіс і репозиторій третьої лабораторної.</summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class BooksController : ControllerBase
{
    private const string NoAuthor = "Автор не вказаний";

    private readonly ICrudServiceAsync<Db.BookModel> _books;
    private readonly IDbRepository<Db.BookModel> _bookRepository;
    private readonly ICrudServiceAsync<Db.AuthorModel> _authors;
    private readonly IDbRepository<Db.AuthorModel> _authorRepository;

    public BooksController(
        ICrudServiceAsync<Db.BookModel> books,
        IDbRepository<Db.BookModel> bookRepository,
        ICrudServiceAsync<Db.AuthorModel> authors,
        IDbRepository<Db.AuthorModel> authorRepository)
    {
        _books = books;
        _bookRepository = bookRepository;
        _authors = authors;
        _authorRepository = authorRepository;
    }

    /// <summary>Сторінка книг. Пагінація виконується у SQL (Skip/Take), а не в пам'яті.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<BookModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<BookModel>>> GetAll([FromQuery] int page = 1, [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var items = await _books.ReadAllAsync(page, amount);

        Response.Headers["X-Total-Count"] = (await _bookRepository.CountAsync()).ToString();
        return Ok(items.Select(book => book.ToApi()).ToList());
    }

    /// <summary>Фільтрований пошук: умова перетворюється на SQL, а не на перебирання всієї таблиці.</summary>
    [HttpGet("search")]
    [ProducesResponseType(typeof(IEnumerable<BookModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<BookModel>>> Search(
        [FromQuery] string? title = null,
        [FromQuery] int? year = null,
        [FromQuery] int? minPages = null,
        [FromQuery] bool? available = null,
        [FromQuery] int page = 1,
        [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var query = _bookRepository.Query();

        if (!string.IsNullOrWhiteSpace(title))
        {
            query = query.Where(book => book.Title.Contains(title));
        }

        if (year is not null)
        {
            query = query.Where(book => book.PublicationYear == year);
        }

        if (minPages is not null)
        {
            query = query.Where(book => book.PageCount >= minPages);
        }

        if (available is not null)
        {
            query = query.Where(book => book.IsAvailable == available);
        }

        var items = await query.OrderBy(book => book.Id).Skip((page - 1) * amount).Take(amount).ToListAsync();
        return Ok(items.Select(book => book.ToApi()).ToList());
    }

    /// <summary>Скільки книг у базі.</summary>
    [HttpGet("count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Count() => Ok(await _bookRepository.CountAsync());

    /// <summary>Одна книга за публічним ключем.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(BookModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BookModel>> GetById(Guid id)
    {
        var book = await _books.ReadAsync(id);

        return book is null ? NotFoundBook(id) : Ok(book.ToApi());
    }

    /// <summary>Автор книги — зв'язок один-до-багатьох у бік від книги.</summary>
    [HttpGet("{id:guid}/author")]
    [ProducesResponseType(typeof(AuthorModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuthorModel>> GetAuthor(Guid id)
    {
        var book = await _books.ReadAsync(id);

        if (book is null)
        {
            return NotFoundBook(id);
        }

        if (book.AuthorId is null)
        {
            return Problem($"У книги {id} автора не прив'язано", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
        }

        var author = await _authorRepository.GetByIdAsync(book.AuthorId.Value);
        return author is null
            ? Problem("Автор книги зник з бази", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено")
            : Ok(author.ToApi());
    }

    /// <summary>Створення книги: 201 Created і адрес нового ресурса у заголовку Location. Потрібна роль бібліотекаря.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(BookModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookModel>> Create(BookWriteModel model)
    {
        var (authorName, authorKey, error) = await ResolveAuthorAsync(model.AuthorId);

        if (error is not null)
        {
            return error;
        }

        var book = new Db.BookModel();
        book.Apply(model, authorName, authorKey);

        if (!await _books.CreateAsync(book))
        {
            return Problem("Книгу з таким публічним ключем уже створено", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        if (!await _books.SaveAsync())
        {
            return Problem($"База відхилила запис: ISBN {model.Isbn} уже зайнятий або порушено CHECK-обмеження", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return CreatedAtAction(nameof(GetById), new { id = book.PublicId }, book.ToApi());
    }

    /// <summary>Повна заміна книги. Успіх — 204 NoContent без тіла; роль бібліотекаря або адміністратора.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, BookWriteModel model)
    {
        var book = await _books.ReadAsync(id);

        if (book is null)
        {
            return NotFoundBook(id);
        }

        var (authorName, authorKey, error) = await ResolveAuthorAsync(model.AuthorId);

        if (error is not null)
        {
            return error;
        }

        book.Apply(model, authorName, authorKey);

        if (!await _books.UpdateAsync(book))
        {
            return NotFoundBook(id);
        }

        if (!await _books.SaveAsync())
        {
            return Problem($"База відхилила оновлення: ISBN {model.Isbn} уже зайнятий або порушено CHECK-обмеження", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return NoContent();
    }

    /// <summary>Видалення книги; видачі каскадно прибираються разом із нею. Лише адміністратор.</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var book = await _books.ReadAsync(id);

        if (book is null)
        {
            return NotFoundBook(id);
        }

        if (!await _books.RemoveAsync(book) || !await _books.SaveAsync())
        {
            return NotFoundBook(id);
        }

        return NoContent();
    }

    private ObjectResult NotFoundBook(Guid id) =>
        Problem($"Книги з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");

    private async Task<(string AuthorName, int? AuthorKey, ObjectResult? Error)> ResolveAuthorAsync(Guid? authorId)
    {
        if (authorId is null)
        {
            return (NoAuthor, null, null);
        }

        var author = await _authors.ReadAsync(authorId.Value);

        if (author is null)
        {
            return (NoAuthor, null, Problem($"Автора з Id {authorId} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено"));
        }

        return (author.FullName, author.Id, null);
    }
}
