using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.MatchingRules;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record CreateMatchingRuleCommand(
    [Range(0, int.MaxValue)] int Priority,
    [Required, MinLength(1)] Dictionary<string, string> Conditions,
    Guid TargetWorkoutPlanId) : ICommand<MatchingRuleDto>;

public sealed class CreateMatchingRuleCommandHandler(
    IMatchingRuleRepository ruleRepository,
    IWorkoutPlanRepository planRepository)
    : ICommandHandler<CreateMatchingRuleCommand, MatchingRuleDto>
{
    public async Task<MatchingRuleDto> ExecuteAsync(
        CreateMatchingRuleCommand command,
        CancellationToken ct)
    {
        await MatchingRuleValidation.ValidateAsync(
            command.Priority, command.Conditions, command.TargetWorkoutPlanId, null,
            ruleRepository, planRepository, ct);

        var rule = MatchingRule.Create(
            command.Priority,
            JsonSerializer.Serialize(command.Conditions),
            command.TargetWorkoutPlanId);
        await ruleRepository.AddAsync(rule, ct);
        return MatchingRuleDto.From(rule);
    }
}
