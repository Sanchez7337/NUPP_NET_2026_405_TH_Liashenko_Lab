using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Library.REST.Swagger;

/// <summary>
/// Позначає в Swagger UI лише ті операції, що справді закриті [Authorize],
/// щоб кнопка Authorize не виглядала обов'язковою для публічних кінцевих точок.
/// </summary>
public sealed class AuthorizationSecurityFilter : IOperationFilter
{
    private const string BearerScheme = "Bearer";

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var protectedByRole = context.MethodInfo.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any() ||
            context.MethodInfo.DeclaringType?.GetCustomAttributes(true).OfType<AuthorizeAttribute>().Any() == true;

        if (!protectedByRole)
        {
            return;
        }

        operation.Security = new List<OpenApiSecurityRequirement>
        {
            new()
            {
                [new OpenApiSecuritySchemeReference(BearerScheme, context.Document)] = new List<string>()
            }
        };
    }
}