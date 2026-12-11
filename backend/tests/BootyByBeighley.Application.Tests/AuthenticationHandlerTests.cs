using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Users.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.Users;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class AuthenticationHandlerTests
{
    [Fact]
    public async Task RegisterStudent__GivenValidDetails__ShouldHashPasswordAndCreateStudent()
    {
        var userRepository = Substitute.For<IUserRepository>();
        var passwordService = Substitute.For<IUserPasswordService>();
        passwordService.HashPassword("secure-password-123").Returns("password-hash");
        var handler = new RegisterStudentCommandHandler(userRepository, passwordService);
        var command = new RegisterStudentCommand(
            " Student@Example.com ",
            "secure-password-123",
            "Sample",
            "Student");

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Student", result.Role);
        Assert.Equal("student@example.com", result.Email);
        await userRepository.Received(1).AddAsync(
            Arg.Is<User>(user =>
                user.Role == UserRole.Student &&
                user.PasswordHash == "password-hash" &&
                user.Email == "student@example.com"),
            CancellationToken.None);
    }

    [Fact]
    public async Task RegisterStudent__GivenExistingEmail__ShouldThrowConflict()
    {
        var userRepository = Substitute.For<IUserRepository>();
        var passwordService = Substitute.For<IUserPasswordService>();
        userRepository.GetByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(User.CreateStudent("student@example.com", "hash", "Existing", "Student"));
        var handler = new RegisterStudentCommandHandler(userRepository, passwordService);

        var action = () => handler.ExecuteAsync(
            new RegisterStudentCommand(
                "student@example.com",
                "secure-password-123",
                "Sample",
                "Student"),
            CancellationToken.None);

        await Assert.ThrowsAsync<UserAlreadyExistsException>(action);
        await userRepository.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
        passwordService.DidNotReceive().HashPassword(Arg.Any<string>());
    }

    [Fact]
    public async Task Login__GivenValidCredentials__ShouldReturnAuthenticatedUser()
    {
        var userRepository = Substitute.For<IUserRepository>();
        var passwordService = Substitute.For<IUserPasswordService>();
        var user = User.CreateStudent(
            "student@example.com",
            "password-hash",
            "Sample",
            "Student");
        userRepository.GetByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(user);
        passwordService.VerifyPassword("password-hash", "secure-password-123")
            .Returns(true);
        var handler = new LoginCommandHandler(userRepository, passwordService);

        var result = await handler.ExecuteAsync(
            new LoginCommand("Student@Example.com", "secure-password-123"),
            CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(user.Id, result.Id);
        Assert.Equal("Student", result.Role);
    }

    [Fact]
    public async Task Login__GivenInvalidCredentials__ShouldReturnNull()
    {
        var userRepository = Substitute.For<IUserRepository>();
        var passwordService = Substitute.For<IUserPasswordService>();
        var user = User.CreateStudent(
            "student@example.com",
            "password-hash",
            "Sample",
            "Student");
        userRepository.GetByEmailAsync("student@example.com", Arg.Any<CancellationToken>())
            .Returns(user);
        passwordService.VerifyPassword("password-hash", "wrong-password")
            .Returns(false);
        var handler = new LoginCommandHandler(userRepository, passwordService);

        var result = await handler.ExecuteAsync(
            new LoginCommand("student@example.com", "wrong-password"),
            CancellationToken.None);

        Assert.Null(result);
    }
}
