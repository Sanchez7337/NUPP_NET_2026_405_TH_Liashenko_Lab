using Library.Common.Services;
using Library.Infrastructure.Repositories;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>REST API для категорій журналів.</summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class CategoriesController : ControllerBase
{
    private readonly ICrudServiceAsync<Db.CategoryModel> _categories;
    private readonly IDbRepository<Db.CategoryModel> _categoryRepository;
    private readonly IDbRepository<Db.MagazineModel> _magazineRepository;

    public CategoriesController(
        ICrudServiceAsync<Db.CategoryModel> categories,
        IDbRepository<Db.CategoryModel> categoryRepository,
        IDbRepository<Db.MagazineModel> magazineRepository)
    {
        _categories = categories;
        _categoryRepository = categoryRepository;
        _magazineRepository = magazineRepository;
    }

    /// <summary>Сторінка категорій (довідник невеликий, але пагінація та сама, що й в решти ресурсів).</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<CategoryModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<CategoryModel>>> GetAll([FromQuery] int page = 1, [FromQuery] int amount = 20)
    {
        if (page < 1 || amount < 1)
        {
            return Problem("Параметри page та amount мають бути додатними", statusCode: StatusCodes.Status400BadRequest, title: "Невірні параметри");
        }

        var items = await _categories.ReadAllAsync(page, amount);

        Response.Headers["X-Total-Count"] = (await _categoryRepository.CountAsync()).ToString();
        return Ok(items.Select(category => category.ToApi()).ToList());
    }

    /// <summary>Скільки категорій у базі.</summary>
    [HttpGet("count")]
    [ProducesResponseType(typeof(int), StatusCodes.Status200OK)]
    public async Task<ActionResult<int>> Count() => Ok(await _categoryRepository.CountAsync());

    /// <summary>Категорія за публічним ключем.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CategoryModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CategoryModel>> GetById(Guid id)
    {
        var category = await _categories.ReadAsync(id);

        return category is null ? NotFoundCategory(id) : Ok(category.ToApi());
    }

    /// <summary>Журнали категорії — зворотний бік зв'язку багато-до-багатьох.</summary>
    [HttpGet("{id:guid}/magazines")]
    [ProducesResponseType(typeof(IEnumerable<MagazineModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<MagazineModel>>> GetMagazines(Guid id)
    {
        var category = await _categories.ReadAsync(id);

        if (category is null)
        {
            return NotFoundCategory(id);
        }

        var magazines = await _magazineRepository.Query()
            .Where(magazine => magazine.Categories.Any(link => link.PublicId == id))
            .OrderBy(magazine => magazine.Id)
            .ToListAsync();

        return Ok(magazines.Select(magazine => magazine.ToApi()).ToList());
    }

    /// <summary>Створення категорії: 201 Created + Location; повторна назва — 409. Потрібна роль бібліотекаря.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(CategoryModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CategoryModel>> Create(CategoryWriteModel model)
    {
        if (await _categoryRepository.Query().AnyAsync(category => category.Name == model.Name))
        {
            return Problem($"Категорія «{model.Name}» уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var category = new Db.CategoryModel();
        category.Apply(model);

        if (!await _categories.CreateAsync(category))
        {
            return Problem("Категорія з таким публічним ключем уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        if (!await _categories.SaveAsync())
        {
            return Problem($"База відхилила запис: назва «{model.Name}» зайнята (унікальний індекс)", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return CreatedAtAction(nameof(GetById), new { id = category.PublicId }, category.ToApi());
    }

    /// <summary>Заміна категорії: 204 NoContent; роль бібліотекаря або адміністратора.</summary>
    [Authorize(Roles = "Librarian,Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(Guid id, CategoryWriteModel model)
    {
        var category = await _categories.ReadAsync(id);

        if (category is null)
        {
            return NotFoundCategory(id);
        }

        if (await _categoryRepository.Query().AnyAsync(item => item.Name == model.Name && item.PublicId != id))
        {
            return Problem($"Категорія «{model.Name}» уже є", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        category.Apply(model);

        if (!await _categories.UpdateAsync(category))
        {
            return NotFoundCategory(id);
        }

        if (!await _categories.SaveAsync())
        {
            return Problem("База відхилила оновлення", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        return NoContent();
    }

    /// <summary>Видалення категорії; прив'язки журналів каскадно зникають. Лише адміністратор.</summary>
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id)
    {
        var category = await _categories.ReadAsync(id);

        if (category is null)
        {
            return NotFoundCategory(id);
        }

        if (!await _categories.RemoveAsync(category) || !await _categories.SaveAsync())
        {
            return NotFoundCategory(id);
        }

        return NoContent();
    }

    private ObjectResult NotFoundCategory(Guid id) =>
        Problem($"Категорії з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
}
