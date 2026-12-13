using BootyByBeighley.Domain.MatchingRules;

namespace BootyByBeighley.Application.Common.Interfaces;

public interface IMatchingRuleRepository
{
    Task<List<MatchingRule>> GetAllAsync(CancellationToken ct);
    Task<List<MatchingRule>> GetActiveByPriorityAsync(CancellationToken ct);
    Task<MatchingRule?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<bool> IsPriorityTakenAsync(int priority, Guid? excludingRuleId, CancellationToken ct);
    Task AddAsync(MatchingRule rule, CancellationToken ct);
    Task UpdateAsync(MatchingRule rule, CancellationToken ct);
}
