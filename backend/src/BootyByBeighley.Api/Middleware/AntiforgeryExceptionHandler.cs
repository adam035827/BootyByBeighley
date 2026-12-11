using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;

namespace BootyByBeighley.Api.Middleware;

public sealed class AntiforgeryExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is not AntiforgeryValidationException)
            return false;

        await Results.Problem(
            detail: "The CSRF token is missing or invalid.",
            instance: httpContext.Request.Path,
            statusCode: StatusCodes.Status400BadRequest,
            title: "Request validation failed",
            type: "https://tools.ietf.org/html/rfc9110#section-15.5.1")
            .ExecuteAsync(httpContext);

        return true;
    }
}
