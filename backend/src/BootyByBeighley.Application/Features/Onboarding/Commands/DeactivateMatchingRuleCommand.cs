using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record DeactivateMatchingRuleCommand(Guid RuleId) : ICommand<bool>;

public sealed class DeactivateMatchingRuleCommandHandler(IMatchingRuleRepository ruleRepository)
    : ICommandHandler<DeactivateMatchingRuleCommand, bool>
{
    public async Task<bool> ExecuteAsync(DeactivateMatchingRuleCommand command, CancellationToken ct)
    {
        var rule = await ruleRepository.GetByIdAsync(command.RuleId, ct)
            ?? throw new KeyNotFoundException("The matching rule was not found.");
        if (!rule.IsActive)
            return true;

        rule.Deactivate();
        await ruleRepository.UpdateAsync(rule, ct);
        return true;
    }
}
