using BootyByBeighley.Application.Common.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace BootyByBeighley.Infrastructure.Security;

internal sealed class UserPasswordService : IUserPasswordService
{
    private static readonly object PasswordHashUser = new();
    private readonly PasswordHasher<object> passwordHasher = new();
    private readonly string dummyHash;

    public UserPasswordService()
    {
        dummyHash = HashPassword(Guid.NewGuid().ToString("N"));
    }

    public string HashPassword(string password)
    {
        return passwordHasher.HashPassword(PasswordHashUser, password);
    }

    public bool VerifyPassword(string? passwordHash, string password)
    {
        var hasUsableHash = !string.IsNullOrWhiteSpace(passwordHash);
        try
        {
            var verificationResult = passwordHasher.VerifyHashedPassword(
                PasswordHashUser,
                hasUsableHash ? passwordHash! : dummyHash,
                password);

            return hasUsableHash && verificationResult != PasswordVerificationResult.Failed;
        }
        catch (FormatException)
        {
            passwordHasher.VerifyHashedPassword(PasswordHashUser, dummyHash, password);
            return false;
        }
    }
}
