using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.MatchingRules;
using BootyByBeighley.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BootyByBeighley.Infrastructure.Repositories;

internal sealed class MatchingRuleRepository(AppDbContext context) : IMatchingRuleRepository
{
    public Task<List<MatchingRule>> GetAllAsync(CancellationToken ct) =>
        context.MatchingRules
            .OrderByDescending(rule => rule.IsActive)
            .ThenBy(rule => rule.Priority)
            .ToListAsync(ct);

    public Task<List<MatchingRule>> GetActiveByPriorityAsync(CancellationToken ct) =>
        context.MatchingRules
            .Where(rule => rule.IsActive)
            .OrderBy(rule => rule.Priority)
            .ToListAsync(ct);

    public Task<MatchingRule?> GetByIdAsync(Guid id, CancellationToken ct) =>
        context.MatchingRules.FirstOrDefaultAsync(rule => rule.Id == id, ct);

    public Task<bool> IsPriorityTakenAsync(int priority, Guid? excludingRuleId, CancellationToken ct) =>
        context.MatchingRules.AnyAsync(
            rule => rule.IsActive && rule.Priority == priority &&
                (!excludingRuleId.HasValue || rule.Id != excludingRuleId.Value),
            ct);

    public async Task AddAsync(MatchingRule rule, CancellationToken ct)
    {
        context.MatchingRules.Add(rule);
        await SaveAsync(ct);
    }

    public async Task UpdateAsync(MatchingRule rule, CancellationToken ct)
    {
        context.MatchingRules.Update(rule);
        await SaveAsync(ct);
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_MatchingRules_Priority"
            })
        {
            throw new InvalidOperationException(
                "An active matching rule already uses this priority.",
                exception);
        }
    }
}
