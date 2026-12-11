using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Users.Queries;

public record GetCurrentUserQuery(Guid UserId) : IQuery<CurrentUserDto?>;

public sealed class GetCurrentUserQueryHandler(IUserRepository userRepository)
    : IQueryHandler<GetCurrentUserQuery, CurrentUserDto?>
{
    public async Task<CurrentUserDto?> ExecuteAsync(
        GetCurrentUserQuery query,
        CancellationToken ct)
    {
        var user = await userRepository.GetByIdAsync(query.UserId, ct);
        if (user == null)
            return null;

        return new CurrentUserDto(
            user.Id,
            user.Email,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.Role.ToString());
    }
}

public record CurrentUserDto(
    Guid Id,
    string Email,
    string Name,
    string Role);
