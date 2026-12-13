using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record UpdateMatchingRuleCommand(
    Guid RuleId,
    [Range(0, int.MaxValue)] int Priority,
    [Required, MinLength(1)] Dictionary<string, string> Conditions,
    Guid TargetWorkoutPlanId) : ICommand<MatchingRuleDto>;

public sealed class UpdateMatchingRuleCommandHandler(
    IMatchingRuleRepository ruleRepository,
    IWorkoutPlanRepository planRepository)
    : ICommandHandler<UpdateMatchingRuleCommand, MatchingRuleDto>
{
    public async Task<MatchingRuleDto> ExecuteAsync(
        UpdateMatchingRuleCommand command,
        CancellationToken ct)
    {
        var rule = await ruleRepository.GetByIdAsync(command.RuleId, ct)
            ?? throw new KeyNotFoundException("The matching rule was not found.");
        await MatchingRuleValidation.ValidateAsync(
            command.Priority, command.Conditions, command.TargetWorkoutPlanId, command.RuleId,
            ruleRepository, planRepository, ct);

        rule.Revise(
            command.Priority,
            JsonSerializer.Serialize(command.Conditions),
            command.TargetWorkoutPlanId);
        await ruleRepository.UpdateAsync(rule, ct);
        return MatchingRuleDto.From(rule);
    }
}
