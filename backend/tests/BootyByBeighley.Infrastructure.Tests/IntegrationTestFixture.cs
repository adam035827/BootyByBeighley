using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Infrastructure.Persistence;
using BootyByBeighley.Infrastructure.Seeding;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;
using Xunit.Sdk;

namespace BootyByBeighley.Infrastructure.Tests;

public sealed class ApiIntegrationTestFixture : IAsyncLifetime
{
    public const string CoachEmail = "coach@bootyfitness.com";
    public const string CoachPassword = "Coach!Integration123";

    private PostgreSqlContainer? _database;
    private ApiWebApplicationFactory? _factory;

    public ApiWebApplicationFactory Factory => _factory
        ?? throw SkipException.ForSkip(UnavailableReason ?? "The integration database is unavailable.");

    public string? UnavailableReason { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            _database = new PostgreSqlBuilder("postgres:15-alpine")
                .WithDatabase("booty_by_beighley_tests")
                .WithUsername("postgres")
                .WithPassword("integration-tests")
                .WithCleanUp(true)
                .Build();

            await _database.StartAsync();
        }
        catch (Exception exception)
        {
            UnavailableReason = $"Docker PostgreSQL is unavailable: {exception.Message}";
            return;
        }

        _factory = new ApiWebApplicationFactory(_database.GetConnectionString());
        _ = _factory.Services;
    }

    public async Task ResetDatabaseAsync()
    {
        EnsureAvailable();
        NpgsqlConnection.ClearAllPools();

        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordService = scope.ServiceProvider.GetRequiredService<IUserPasswordService>();

        await context.Database.EnsureDeletedAsync();
        await context.Database.MigrateAsync();
        await SeedData.SeedAsync(context, passwordService, CoachPassword);
        NpgsqlConnection.ClearAllPools();
    }

    public ApiClient CreateClient()
    {
        EnsureAvailable();
        return new ApiClient(Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true
        }));
    }

    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        EnsureAvailable();
        await using var scope = Factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await action(context);
    }

    public void EnsureAvailable()
    {
        if (UnavailableReason is not null)
            throw SkipException.ForSkip(UnavailableReason);
    }

    public async Task DisposeAsync()
    {
        _factory?.Dispose();
        if (_database is not null)
            await _database.DisposeAsync();
    }
}

public sealed class ApiWebApplicationFactory(string connectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                ["Seed:CoachPassword"] = ApiIntegrationTestFixture.CoachPassword,
                ["Azure:BlobStorage:ContainerUri"] = "https://test.blob.core.windows.net/movement-videos"
            }));
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class IntegrationTestCollection : ICollectionFixture<ApiIntegrationTestFixture>
{
    public const string Name = "API integration";
}

public abstract class ApiIntegrationTestBase(ApiIntegrationTestFixture fixture)
{
    protected ApiIntegrationTestFixture Fixture { get; } = fixture;

    protected async Task PrepareAsync() => await Fixture.ResetDatabaseAsync();
}
