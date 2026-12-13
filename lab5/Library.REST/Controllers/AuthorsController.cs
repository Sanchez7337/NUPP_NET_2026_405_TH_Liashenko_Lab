using Library.Common.Services;
using Library.Infrastructure.Repositories;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>REST API для авторів.</summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class AuthorsController : ControllerBase
{
    private readonly ICrudServiceAsync<Db.AuthorModel> _authors;
    private readonly IDbRepository<Db.AuthorModel> _authorRepository;
    private readonly IDbRepository<Db.BookModel> _bookRepository;

    public AuthorsController(
        ICrudServiceAsync<Db.AuthorModel> authors,
        IDbRepository<Db.AuthorModel> authorRepository,
        IDbRepository<Db.BookModel> bookRepository)
    {
        _authors = authors;
        _authorRepository = authorRepository;
        _bookRepository = bookRepository;
    }

    /// <summary>Сторінка авторів.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<AuthorModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<AuthorModel>>> GetAll([FromQuery] int page = 1, [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var items = await _authors.ReadAllAsync(page, amount);

        Response.Headers["X-Total-Count"] = (await _authorRepository.CountAsync()).ToString();
        return Ok(items.Select(author => author.ToApi()).ToList());
    }

    /// <summary>Скільки авторів у базі.</summary>
    [HttpGet("count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Count() => Ok(await _authorRepository.CountAsync());

    /// <summary>Автор за публічним ключем.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AuthorModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuthorModel>> GetById(Guid id)
    {
        var author = await _authors.ReadAsync(id);

        return author is null ? NotFoundAuthor(id) : Ok(author.ToApi());
    }

    /// <summary>Книги автора — зв'язок один-до-багатьох.</summary>
    [HttpGet("{id:guid}/books")]
    [ProducesResponseType(typeof(IEnumerable<BookModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<BookModel>>> GetBooks(Guid id)
    {
        var author = await _authors.ReadAsync(id);

        if (author is null)
        {
            return NotFoundAuthor(id);
        }

        var key = author.Id;
        var books = await _bookRepository.Query().Where(book => book.AuthorId == key).OrderBy(book => book.Id).ToListAsync();
        return Ok(books.Select(book => book.ToApi()).ToList());
    }

    /// <summary>Створення автора: 201 Created + Location. Потрібна роль бібліотекаря.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(AuthorModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AuthorModel>> Create(AuthorWriteModel model)
    {
        var author = new Db.AuthorModel();
        author.Apply(model);

        if (!await _authors.CreateAsync(author))
        {
            return Problem("Автор із таким публічним ключем уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        if (!await _authors.SaveAsync())
        {
            return Problem("База відхилила запис (перевірте рік народження: 1600-2026)", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return CreatedAtAction(nameof(GetById), new { id = author.PublicId }, author.ToApi());
    }

    /// <summary>Заміна автора: 204 NoContent; роль бібліотекаря або адміністратора.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, AuthorWriteModel model)
    {
        var author = await _authors.ReadAsync(id);

        if (author is null)
        {
            return NotFoundAuthor(id);
        }

        author.Apply(model);

        if (!await _authors.UpdateAsync(author))
        {
            return NotFoundAuthor(id);
        }

        if (!await _authors.SaveAsync())
        {
            return Problem("База відхилила оновлення (перевірте рік народження: 1600-2026)", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return NoContent();
    }

    /// <summary>Видалення автора; книги залишаються, але втрачають зв'язок (ON DELETE SET NULL). Лише адміністратор.</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var author = await _authors.ReadAsync(id);

        if (author is null)
        {
            return NotFoundAuthor(id);
        }

        if (!await _authors.RemoveAsync(author) || !await _authors.SaveAsync())
        {
            return NotFoundAuthor(id);
        }

        return NoContent();
    }

    private ObjectResult NotFoundAuthor(Guid id) =>
        Problem($"Автора з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
}
