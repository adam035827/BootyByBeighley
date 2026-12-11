using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class UserPasswordServiceTests
{
    [Fact]
    public void HashPassword__GivenSamePasswordTwice__ShouldUseDifferentSalts()
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();

        var firstHash = service.HashPassword("secure-password-123");
        var secondHash = service.HashPassword("secure-password-123");

        Assert.NotEqual(firstHash, secondHash);
    }

    [Fact]
    public void VerifyPassword__GivenMatchingGeneratedHash__ShouldReturnTrue()
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();
        var passwordHash = service.HashPassword("secure-password-123");

        var result = service.VerifyPassword(passwordHash, "secure-password-123");

        Assert.True(result);
    }

    [Fact]
    public void VerifyPassword__GivenWrongPassword__ShouldReturnFalse()
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();
        var passwordHash = service.HashPassword("secure-password-123");

        var result = service.VerifyPassword(passwordHash, "wrong-password");

        Assert.False(result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void VerifyPassword__GivenMissingStoredHash__ShouldReturnFalse(string? passwordHash)
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();

        var result = service.VerifyPassword(passwordHash, "secure-password-123");

        Assert.False(result);
    }

    [Fact]
    public void VerifyPassword__GivenMalformedStoredHash__ShouldReturnFalse()
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();

        var result = service.VerifyPassword("not-a-valid-password-hash", "secure-password-123");

        Assert.False(result);
    }

    [Fact]
    public void VerifyPassword__GivenLegacyHashNeedingRehash__ShouldReturnTrue()
    {
        using var provider = CreateProvider();
        var service = provider.GetRequiredService<IUserPasswordService>();
        var legacyHasher = new PasswordHasher<object>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2,
        }));
        var passwordHash = legacyHasher.HashPassword(new object(), "secure-password-123");

        var result = service.VerifyPassword(passwordHash, "secure-password-123");

        Assert.True(result);
    }

    private static ServiceProvider CreateProvider()
    {
        var configuration = Substitute.For<IConfiguration>();
        var connectionStrings = Substitute.For<IConfigurationSection>();
        configuration.GetSection("ConnectionStrings").Returns(connectionStrings);
        connectionStrings["DefaultConnection"].Returns("Host=localhost;Database=test;Username=test;Password=test");
        configuration["Azure:BlobStorage:ContainerUri"]
            .Returns("https://example.blob.core.windows.net/videos");

        var services = new ServiceCollection();
        services.AddInfrastructure(configuration);
        return services.BuildServiceProvider();
    }
}
