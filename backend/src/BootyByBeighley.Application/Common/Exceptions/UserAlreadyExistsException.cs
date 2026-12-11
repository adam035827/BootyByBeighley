namespace BootyByBeighley.Application.Common.Exceptions;

public sealed class UserAlreadyExistsException(string email)
    : Exception($"An account with email {email} already exists");
