using Library.Common.Services;
using Library.Infrastructure.Repositories;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>REST API для журналів.</summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class MagazinesController : ControllerBase
{
    private readonly ICrudServiceAsync<Db.MagazineModel> _magazines;
    private readonly IDbRepository<Db.MagazineModel> _magazineRepository;

    public MagazinesController(ICrudServiceAsync<Db.MagazineModel> magazines, IDbRepository<Db.MagazineModel> magazineRepository)
    {
        _magazines = magazines;
        _magazineRepository = magazineRepository;
    }

    /// <summary>Сторінка журналів.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<MagazineModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<MagazineModel>>> GetAll([FromQuery] int page = 1, [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var items = await _magazines.ReadAllAsync(page, amount);

        Response.Headers["X-Total-Count"] = (await _magazineRepository.CountAsync()).ToString();
        return Ok(items.Select(magazine => magazine.ToApi()).ToList());
    }

    /// <summary>Скільки журналів у базі.</summary>
    [HttpGet("count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Count() => Ok(await _magazineRepository.CountAsync());

    /// <summary>Журнал за публічним ключем.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(MagazineModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MagazineModel>> GetById(Guid id)
    {
        var magazine = await _magazines.ReadAsync(id);

        return magazine is null ? NotFoundMagazine(id) : Ok(magazine.ToApi());
    }

    /// <summary>Категорії журналу — таблиця-в'язка MagazineCategories (багато-до-багатьох).</summary>
    [HttpGet("{id:guid}/categories")]
    [ProducesResponseType(typeof(IEnumerable<CategoryModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<CategoryModel>>> GetCategories(Guid id)
    {
        var magazine = await _magazineRepository.Query()
            .Include(item => item.Categories)
            .FirstOrDefaultAsync(item => item.PublicId == id);

        if (magazine is null)
        {
            return NotFoundMagazine(id);
        }

        var categories = magazine.Categories.OrderBy(category => category.Name).Select(category => category.ToApi()).ToList();
        return Ok(categories);
    }

    /// <summary>Створення журналу: 201 Created + Location. Потрібна роль бібліотекаря.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(MagazineModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MagazineModel>> Create(MagazineWriteModel model)
    {
        var magazine = new Db.MagazineModel();
        magazine.Apply(model);

        if (!await _magazines.CreateAsync(magazine))
        {
            return Problem("Журнал із таким публічним ключем уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        if (!await _magazines.SaveAsync())
        {
            return Problem("База відхилила запис (перевірте номер випуску: 1-4000)", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return CreatedAtAction(nameof(GetById), new { id = magazine.PublicId }, magazine.ToApi());
    }

    /// <summary>Заміна журналу: 204 NoContent; роль бібліотекаря або адміністратора.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, MagazineWriteModel model)
    {
        var magazine = await _magazines.ReadAsync(id);

        if (magazine is null)
        {
            return NotFoundMagazine(id);
        }

        magazine.Apply(model);

        if (!await _magazines.UpdateAsync(magazine))
        {
            return NotFoundMagazine(id);
        }

        if (!await _magazines.SaveAsync())
        {
            return Problem("База відхилила оновлення (перевірте номер випуску: 1-4000)", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return NoContent();
    }

    /// <summary>Видалення журналу; прив'язки до категорій каскадно зникають. Лише адміністратор.</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var magazine = await _magazines.ReadAsync(id);

        if (magazine is null)
        {
            return NotFoundMagazine(id);
        }

        if (!await _magazines.RemoveAsync(magazine) || !await _magazines.SaveAsync())
        {
            return NotFoundMagazine(id);
        }

        return NoContent();
    }

    private ObjectResult NotFoundMagazine(Guid id) =>
        Problem($"Журналу з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
}
