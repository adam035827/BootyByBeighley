using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Onboarding.Queries;

public sealed record GetMatchingRulesQuery : IQuery<List<MatchingRuleDto>>;

public sealed class GetMatchingRulesQueryHandler(IMatchingRuleRepository ruleRepository)
    : IQueryHandler<GetMatchingRulesQuery, List<MatchingRuleDto>>
{
    public async Task<List<MatchingRuleDto>> ExecuteAsync(
        GetMatchingRulesQuery query,
        CancellationToken ct)
    {
        var rules = await ruleRepository.GetAllAsync(ct);
        return rules.Select(MatchingRuleDto.From).ToList();
    }
}
