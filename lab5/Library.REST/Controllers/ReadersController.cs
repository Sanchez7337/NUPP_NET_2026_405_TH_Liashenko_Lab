using Library.Common.Services;
using Library.Infrastructure.Repositories;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>
/// REST API для читачів. У картках і переліку є пошта, тобто персональні дані,
/// тож на рівні контролера стоїть [Authorize]: без токена — 401.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
[Authorize]
public class ReadersController : ControllerBase
{
    private readonly ICrudServiceAsync<Db.ReaderModel> _readers;
    private readonly IDbRepository<Db.ReaderModel> _readerRepository;

    public ReadersController(ICrudServiceAsync<Db.ReaderModel> readers, IDbRepository<Db.ReaderModel> readerRepository)
    {
        _readers = readers;
        _readerRepository = readerRepository;
    }

    /// <summary>Сторінка читачів.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ReaderModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<ReaderModel>>> GetAll([FromQuery] int page = 1, [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var items = await _readers.ReadAllAsync(page, amount);

        Response.Headers["X-Total-Count"] = (await _readerRepository.CountAsync()).ToString();
        return Ok(items.Select(reader => reader.ToApi()).ToList());
    }

    /// <summary>Скільки читачів у базі.</summary>
    [HttpGet("count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Count() => Ok(await _readerRepository.CountAsync());

    /// <summary>Читач за публічним ключем.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ReaderModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReaderModel>> GetById(Guid id)
    {
        var reader = await _readers.ReadAsync(id);

        return reader is null ? NotFoundReader(id) : Ok(reader.ToApi());
    }

    /// <summary>Історія видач читача — таблиця-в'язка BorrowRecords (багато-до-багатьох).</summary>
    [HttpGet("{id:guid}/books")]
    [ProducesResponseType(typeof(IEnumerable<BorrowModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<BorrowModel>>> GetBooks(Guid id)
    {
        var reader = await _readerRepository.Query()
            .Include(item => item.Borrows)
            .ThenInclude(borrow => borrow.Book)
            .FirstOrDefaultAsync(item => item.PublicId == id);

        if (reader is null)
        {
            return NotFoundReader(id);
        }

        var borrows = reader.Borrows.OrderBy(borrow => borrow.BorrowedAt).Select(borrow => borrow.ToApi()).ToList();
        return Ok(borrows);
    }

    /// <summary>Створення читача: 201 Created + Location; зайва пошта — 409. Потрібна роль бібліотекаря.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ReaderModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReaderModel>> Create(ReaderWriteModel model)
    {
        if (await _readerRepository.Query().AnyAsync(reader => reader.Email == model.Email))
        {
            return Problem($"Читач з поштою {model.Email} уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var reader = new Db.ReaderModel();
        reader.Apply(model);

        if (!await _readers.CreateAsync(reader))
        {
            return Problem("Читач із таким публічним ключем уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        if (!await _readers.SaveAsync())
        {
            return Problem("База відхилила запис", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return CreatedAtAction(nameof(GetById), new { id = reader.PublicId }, reader.ToApi());
    }

    /// <summary>Заміна читача: 204 NoContent; роль бібліотекаря або адміністратора.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, ReaderWriteModel model)
    {
        var reader = await _readers.ReadAsync(id);

        if (reader is null)
        {
            return NotFoundReader(id);
        }

        if (await _readerRepository.Query().AnyAsync(item => item.Email == model.Email && item.PublicId != id))
        {
            return Problem($"Читач з поштою {model.Email} уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        reader.Apply(model);

        if (!await _readers.UpdateAsync(reader))
        {
            return NotFoundReader(id);
        }

        if (!await _readers.SaveAsync())
        {
            return Problem("База відхилила оновлення", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return NoContent();
    }

    /// <summary>Видалення читача; його видачі каскадно видаляються. Лише адміністратор.</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var reader = await _readers.ReadAsync(id);

        if (reader is null)
        {
            return NotFoundReader(id);
        }

        if (!await _readers.RemoveAsync(reader) || !await _readers.SaveAsync())
        {
            return NotFoundReader(id);
        }

        return NoContent();
    }

    private ObjectResult NotFoundReader(Guid id) =>
        Problem($"Читача з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
}
