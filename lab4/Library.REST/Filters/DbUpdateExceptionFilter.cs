using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace Library.REST.Filters;

/// <summary>
/// Порушення схеми (унікальний індекс, CHECK-обмеження) EF Core кидає як DbUpdateException.
/// Фільтр збирає це в одну відповідь, щоб контролери не повторювали текст помилки:
/// зайнятий ключ — 409 Conflict, інше порушення схеми — 400 Bad Request.
/// </summary>
public sealed class DbUpdateExceptionFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not DbUpdateException exception)
        {
            return;
        }

        var message = exception.InnerException?.Message ?? exception.Message;
        var conflict = message.Contains("UNIQUE constraint", StringComparison.Ordinal);

        var problem = new ProblemDetails
        {
            Title = conflict ? "Конфлікт" : "Невірні дані",
            Status = conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest,
            Detail = message,
            Type = conflict
                ? "https://tools.ietf.org/html/rfc9110#section-15.5.10"
                : "https://tools.ietf.org/html/rfc9110#section-15.5.1",
            Instance = context.HttpContext.Request.Path,
        };

        context.Result = new ObjectResult(problem) { StatusCode = problem.Status };
        context.ExceptionHandled = true;
    }
}
