using System.Security.Claims;
using Library.Infrastructure.Repositories;
using Library.Infrastructure.Security;
using Library.REST.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Db = Library.Infrastructure.Models;

namespace Library.REST.Controllers;

/// <summary>
/// Бронювання книг. Усі три кінцеві точки закриті атрибутом [Authorize]: без токену
/// в заголовку Authorization сервер відповідає 401, а читач не може повернути чужу видачу — 403.
/// </summary>
[ApiController]
[Route("api/borrows")]
[Produces("application/json")]
[Authorize]
public class BorrowsController : ControllerBase
{
    private readonly IDbRepository<Db.BorrowRecordModel> _borrows;
    private readonly IDbRepository<Db.BookModel> _books;
    private readonly IDbRepository<Db.ReaderModel> _readers;
    private readonly UserManager<Db.UserModel> _users;

    public BorrowsController(IDbRepository<Db.BorrowRecordModel> borrows, IDbRepository<Db.BookModel> books,
        IDbRepository<Db.ReaderModel> readers, UserManager<Db.UserModel> users)
    {
        _borrows = borrows;
        _books = books;
        _readers = readers;
        _users = users;
    }

    /// <summary>Забронювати книгу. Успіх — 201 і запис у історії видач.</summary>
    [HttpPost("{bookId:guid}")]
    [ProducesResponseType(typeof(BorrowModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BorrowModel>> Borrow(Guid bookId)
    {
        var readerId = await CurrentReaderIdAsync();

        if (readerId is null)
        {
            return Problem("Обліковий запис не прив'язано до запису читача",
                statusCode: StatusCodes.Status400BadRequest, title: "Не можна забронювати");
        }

        var book = await _books.FindByPublicIdAsync(bookId);

        if (book is null)
        {
            return Problem($"Книги з Id {bookId} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
        }

        if (!book.IsAvailable)
        {
            return Problem($"Книга «{book.Title}» уже зайнята іншим читачем",
                statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var alreadyBorrowed = await _borrows.Query().AnyAsync(record =>
            record.ReaderId == readerId && record.BookId == book.Id && record.ReturnedAt == null);

        if (alreadyBorrowed)
        {
            return Problem($"Читач уже тримає книгу «{book.Title}»",
                statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var reader = await _readers.GetByIdAsync(readerId.Value);

        if (reader.BorrowedBooksCount >= 100)
        {
            return Problem("Досягнено межу видач 100 — як CHECK CK_Readers_BorrowedBooksCount",
                statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var borrow = new Db.BorrowRecordModel
        {
            ReaderId = reader.Id,
            BookId = book.Id,
            Reader = reader,
            Book = book,
            BorrowedAt = DateTime.Now,
            ReturnedAt = null
        };

        book.IsAvailable = false;
        reader.BorrowedBooksCount += 1;

        await _borrows.AddAsync(borrow);
        await _borrows.SaveChangesAsync();

        return CreatedAtAction(nameof(Mine), borrow.ToApi());
    }

    /// <summary>Повернути книгу. Чужу видачу повернути не можна — 403.</summary>
    [HttpPost("{id:guid}/return")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Return(Guid id)
    {
        var borrow = await _borrows.Query()
            .Include(record => record.Book)
            .FirstOrDefaultAsync(record => record.PublicId == id);

        if (borrow is null)
        {
            return Problem($"Видачі з Id {id} у базі немає", statusCode: StatusCodes.Status404NotFound, title: "Не знайдено");
        }

        var readerId = await CurrentReaderIdAsync();
        var isStaff = User.IsInRole(Roles.Librarian) || User.IsInRole(Roles.Admin);

        if (borrow.ReaderId != readerId && !isStaff)
        {
            return Problem("Повернути можна лише власну видачу",
                statusCode: StatusCodes.Status403Forbidden, title: "Недостатньо прав");
        }

        if (borrow.ReturnedAt is not null)
        {
            return Problem("Цю книгу вже повернуто", statusCode: StatusCodes.Status409Conflict, title: "Конфлікт");
        }

        var reader = await _readers.GetByIdAsync(borrow.ReaderId);

        borrow.ReturnedAt = DateTime.Now;
        borrow.Book!.IsAvailable = true;
        reader.BorrowedBooksCount = Math.Max(0, reader.BorrowedBooksCount - 1);

        await _borrows.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>Історія видач поточного користувача.</summary>
    [HttpGet("me")]
    [ProducesResponseType(typeof(IEnumerable<BorrowModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IEnumerable<BorrowModel>>> Mine()
    {
        var readerId = await CurrentReaderIdAsync();

        if (readerId is null)
        {
            return Problem("Обліковий запис не прив'язано до запису читача",
                statusCode: StatusCodes.Status400BadRequest, title: "Немає історії видач");
        }

        var records = await _borrows.Query()
            .Include(record => record.Book)
            .Where(record => record.ReaderId == readerId)
            .OrderByDescending(record => record.BorrowedAt)
            .ToListAsync();

        return Ok(records.Select(record => record.ToApi()).ToList());
    }

    private async Task<int?> CurrentReaderIdAsync()
    {
        var user = await _users.FindByIdAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty);

        return user?.ReaderId;
    }
}
