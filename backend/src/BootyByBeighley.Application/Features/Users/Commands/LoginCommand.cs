using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Users.Commands;

public record LoginCommand(
    [Required][EmailAddress][StringLength(255)] string Email,
    [Required][StringLength(128)] string Password
) : ICommand<UserDto?>;

public sealed class LoginCommandHandler(
    IUserRepository userRepository,
    IUserPasswordService passwordService)
    : ICommandHandler<LoginCommand, UserDto?>
{
    public async Task<UserDto?> ExecuteAsync(LoginCommand command, CancellationToken ct)
    {
        var user = await userRepository.GetByEmailAsync(
            command.Email.Trim().ToLowerInvariant(), ct);

        if (!passwordService.VerifyPassword(user?.PasswordHash, command.Password))
            return null;

        return new UserDto(
            user!.Id,
            user.Email,
            user.FirstName,
            user.LastName,
            user.Role.ToString(),
            user.SubscriptionStatus.ToString());
    }
}
