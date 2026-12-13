using System.Text.Json;
using BootyByBeighley.Domain.MatchingRules;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Onboarding;

public sealed record MatchingRuleDto(
    Guid Id,
    int Priority,
    Dictionary<string, string> Conditions,
    Guid TargetWorkoutPlanId,
    bool IsActive)
{
    public static MatchingRuleDto From(MatchingRule rule) => new(
        rule.Id,
        rule.Priority,
        JsonSerializer.Deserialize<Dictionary<string, string>>(rule.RuleDefinition) ?? [],
        rule.TargetWorkoutPlanId,
        rule.IsActive);
}

internal static class MatchingRuleValidation
{
    public static async Task ValidateAsync(
        int priority,
        Dictionary<string, string>? conditions,
        Guid targetWorkoutPlanId,
        Guid? excludingRuleId,
        IMatchingRuleRepository ruleRepository,
        IWorkoutPlanRepository planRepository,
        CancellationToken ct)
    {
        if (priority < 0)
            throw new ArgumentException("Priority must be non-negative.", nameof(priority));
        if (conditions is null || conditions.Count == 0)
            throw new ArgumentException("At least one condition is required.", nameof(conditions));

        foreach (var (key, value) in conditions)
        {
            var question = OnboardingQuestionCatalog.FindByKey(key)
                ?? throw new ArgumentException($"Unknown question key '{key}'.", nameof(conditions));
            if (!question.Options.Contains(value, StringComparer.Ordinal))
                throw new ArgumentException(
                    $"'{value}' is not a valid option for '{key}'.",
                    nameof(conditions));
        }

        var plan = targetWorkoutPlanId == Guid.Empty
            ? null
            : await planRepository.GetByIdAsync(targetWorkoutPlanId, ct);
        if (plan is null)
            throw new KeyNotFoundException("The target workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The target workout plan must be published.");
        if (conditions.TryGetValue(OnboardingQuestionCatalog.TrainingFrequency, out var frequencyText) &&
            int.TryParse(frequencyText, out var frequency) &&
            frequency != plan.TrainingFrequencyDaysPerWeek)
        {
            throw new ArgumentException(
                "The training frequency condition must equal the target plan frequency.",
                nameof(conditions));
        }
        if (await ruleRepository.IsPriorityTakenAsync(priority, excludingRuleId, ct))
            throw new InvalidOperationException("An active matching rule already uses this priority.");
    }
}
