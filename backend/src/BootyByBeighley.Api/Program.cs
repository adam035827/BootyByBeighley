using System.Threading.RateLimiting;
using BootyByBeighley.Api.Features;
using BootyByBeighley.Api.Middleware;
using BootyByBeighley.Application;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Infrastructure;
using BootyByBeighley.Infrastructure.Persistence;
using BootyByBeighley.Infrastructure.Seeding;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

var dataProtectionBuilder = builder.Services
    .AddDataProtection()
    .SetApplicationName("BootyByBeighley");
var dataProtectionKeyPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(dataProtectionKeyPath))
{
    var keyDirectory = new DirectoryInfo(dataProtectionKeyPath);
    keyDirectory.Create();
    dataProtectionBuilder.PersistKeysToFileSystem(keyDirectory);
}
else if (!builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException("DataProtection:KeysPath must be configured outside Development.");
}

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = ".BootyByBeighley.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events.OnValidatePrincipal = async context =>
        {
            var userIdClaim = context.Principal?.FindFirst("sub")?.Value;
            if (!Guid.TryParse(userIdClaim, out var userId))
            {
                context.RejectPrincipal();
                return;
            }

            var userRepository = context.HttpContext.RequestServices
                .GetRequiredService<IUserRepository>();
            var user = await userRepository.GetByIdAsync(userId, context.HttpContext.RequestAborted);
            if (user == null)
            {
                context.RejectPrincipal();
                return;
            }

            var identity = (System.Security.Claims.ClaimsIdentity?)context.Principal?.Identity;
            if (identity == null)
            {
                context.RejectPrincipal();
                return;
            }

            var currentRole = user.Role.ToString();
            if (!identity.Claims.Any(claim => claim.Type == identity.RoleClaimType && claim.Value == currentRole))
            {
                foreach (var roleClaim in identity.Claims
                    .Where(claim => claim.Type == identity.RoleClaimType)
                    .ToList())
                {
                    identity.RemoveClaim(roleClaim);
                }

                identity.AddClaim(new System.Security.Claims.Claim(identity.RoleClaimType, currentRole));
                context.ShouldRenew = true;
            }
        };
        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy("Coach", policy => policy.RequireRole("Coach"))
    .AddPolicy("Student", policy => policy.RequireRole("Student"));

builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = ".BootyByBeighley.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.HeaderName = "X-CSRF-TOKEN";
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        await Results.Problem(
            detail: "Too many authentication attempts. Try again later.",
            instance: context.HttpContext.Request.Path,
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "Rate limit exceeded",
            type: "https://tools.ietf.org/html/rfc6585#section-4")
            .ExecuteAsync(context.HttpContext);
    };
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddExceptionHandler<AntiforgeryExceptionHandler>();
builder.Services.AddProblemDetails();

var app = builder.Build();

// Apply migrations and seed data in development
if (app.Environment.IsDevelopment())
{
    using (var scope = app.Services.CreateScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordService = scope.ServiceProvider.GetRequiredService<IUserPasswordService>();
        await context.Database.MigrateAsync();
        await SeedData.SeedAsync(
            context,
            passwordService,
            builder.Configuration["Seed:CoachPassword"]);
    }
}

app.MapOpenApi();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Map all feature endpoints
app.MapAuthEndpoints();
app.MapStudentEndpoints();
app.MapCoachEndpoints();
app.MapProgressEndpoints();
app.MapOnboardingEndpoints();

app.Run();

public partial class Program;
