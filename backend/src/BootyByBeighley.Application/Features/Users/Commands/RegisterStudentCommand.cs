using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.Users;

namespace BootyByBeighley.Application.Features.Users.Commands;

public record RegisterStudentCommand(
    [Required][EmailAddress][StringLength(255)] string Email,
    [Required][StringLength(128, MinimumLength = 12)] string Password,
    [Required][StringLength(100, MinimumLength = 1)] string FirstName,
    [Required][StringLength(100, MinimumLength = 1)] string LastName
) : ICommand<UserDto>;

public sealed class RegisterStudentCommandHandler(
    IUserRepository userRepository,
    IUserPasswordService passwordService)
    : ICommandHandler<RegisterStudentCommand, UserDto>
{
    public async Task<UserDto> ExecuteAsync(RegisterStudentCommand command, CancellationToken ct)
    {
        var normalizedEmail = command.Email.Trim().ToLowerInvariant();
        var existing = await userRepository.GetByEmailAsync(normalizedEmail, ct);
        if (existing != null)
            throw new UserAlreadyExistsException(normalizedEmail);

        var passwordHash = passwordService.HashPassword(command.Password);
        var user = User.CreateStudent(
            normalizedEmail,
            passwordHash,
            command.FirstName,
            command.LastName);
        await userRepository.AddAsync(user, ct);

        return new UserDto(
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName,
            user.Role.ToString(),
            user.SubscriptionStatus.ToString());
    }
}

public record UserDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string Role,
    string SubscriptionStatus);
