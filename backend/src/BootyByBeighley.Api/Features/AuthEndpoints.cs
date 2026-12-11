using System.Security.Claims;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Users.Commands;
using BootyByBeighley.Application.Features.Users.Queries;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BootyByBeighley.Api.Features;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/auth")
            .WithTags("Auth");

        group.MapGet("/csrf", GetCsrfToken)
            .WithName("GetCsrfToken")
            .Produces<AntiforgeryTokenDto>();

        group.MapPost("/register", RegisterStudent)
            .WithName("RegisterStudent")
            .WithParameterValidation()
            .RequireAntiforgery()
            .RequireRateLimiting("auth")
            .Produces<UserDto>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", Login)
            .WithName("Login")
            .WithParameterValidation()
            .RequireAntiforgery()
            .RequireRateLimiting("auth")
            .Produces<UserDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        var logoutEndpoint = group.MapPost("/logout", (Delegate)Logout);
        logoutEndpoint.WithName("Logout");
        logoutEndpoint.RequireAuthorization();
        logoutEndpoint.RequireAntiforgery();
        logoutEndpoint.Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", GetCurrentUser)
            .WithName("GetCurrentUser")
            .RequireAuthorization()
            .Produces<CurrentUserDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IResult GetCsrfToken(HttpContext http, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        return Results.Ok(new AntiforgeryTokenDto(
            tokens.HeaderName ?? "X-CSRF-TOKEN",
            tokens.RequestToken ?? string.Empty));
    }

    private static async Task<IResult> RegisterStudent(
        RegisterStudentCommand command,
        ICommandHandler<RegisterStudentCommand, UserDto> handler,
        HttpContext http)
    {
        try
        {
            var result = await handler.ExecuteAsync(command, http.RequestAborted);
            return Results.Created($"/api/v1/students/{result.Id}", result);
        }
        catch (UserAlreadyExistsException ex)
        {
            return Results.Problem(
                detail: ex.Message,
                instance: http.Request.Path,
                statusCode: StatusCodes.Status409Conflict,
                title: "Registration failed",
                type: "https://tools.ietf.org/html/rfc9110#section-15.5.10");
        }
    }

    private static async Task<IResult> Login(
        LoginCommand command,
        ICommandHandler<LoginCommand, UserDto?> handler,
        HttpContext http)
    {
        var result = await handler.ExecuteAsync(command, http.RequestAborted);
        if (result == null)
        {
            return Results.Problem(
                detail: "The email or password is invalid.",
                instance: http.Request.Path,
                statusCode: StatusCodes.Status401Unauthorized,
                title: "Authentication failed",
                type: "https://tools.ietf.org/html/rfc9110#section-15.5.2");
        }

        var identity = new ClaimsIdentity(
        [
            new Claim("sub", result.Id.ToString()),
            new Claim("name", $"{result.FirstName} {result.LastName}".Trim()),
            new Claim("email", result.Email),
            new Claim("role", result.Role)
        ],
        CookieAuthenticationDefaults.AuthenticationScheme,
        "name",
        "role");

        await http.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });

        return Results.Ok(result);
    }

    private static async Task<NoContent> Logout(HttpContext http)
    {
        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetCurrentUser(
        HttpContext http,
        IQueryHandler<GetCurrentUserQuery, CurrentUserDto?> handler)
    {
        var userIdClaim = http.User.FindFirst("sub")?.Value;
        if (!Guid.TryParse(userIdClaim, out var userId))
            return Results.Unauthorized();

        var result = await handler.ExecuteAsync(
            new GetCurrentUserQuery(userId), http.RequestAborted);

        return result == null
            ? Results.NotFound()
            : Results.Ok(result);
    }
}

public record AntiforgeryTokenDto(string HeaderName, string RequestToken);
