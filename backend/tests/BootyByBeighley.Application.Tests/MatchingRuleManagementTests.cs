using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.MatchingRules;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class MatchingRuleManagementTests
{
    [Fact]
    public async Task Create__GivenValidPublishedTargetAndUniquePriority__CreatesActiveRule()
    {
        var fixture = CreateFixture();

        var result = await fixture.Handler.ExecuteAsync(
            new CreateMatchingRuleCommand(
                2,
                new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.FitnessLevel] = "Beginner"
                },
                fixture.Plan.Id),
            CancellationToken.None);

        Assert.True(result.IsActive);
        Assert.Equal(fixture.Plan.Id, result.TargetWorkoutPlanId);
        await fixture.RuleRepository.Received(1).AddAsync(
            Arg.Is<MatchingRule>(rule => rule.Id == result.Id && rule.Priority == 2),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create__GivenDuplicateActivePriority__RejectsRule()
    {
        var fixture = CreateFixture();
        fixture.RuleRepository
            .IsPriorityTakenAsync(2, null, Arg.Any<CancellationToken>())
            .Returns(true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None));

        Assert.Contains("priority", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.RuleRepository.DidNotReceive().AddAsync(
            Arg.Any<MatchingRule>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create__GivenDraftTargetPlan__RejectsRule()
    {
        var fixture = CreateFixture(published: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None));

        Assert.Contains("published", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Create__GivenInvalidConditionOption__RejectsRule()
    {
        var fixture = CreateFixture();
        var command = ValidCommand(fixture) with
        {
            Conditions = new Dictionary<string, string>
            {
                [OnboardingQuestionCatalog.FitnessLevel] = "Expert"
            }
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(command, CancellationToken.None));

        Assert.Contains("valid option", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.PlanRepository.DidNotReceive().GetByIdAsync(
            Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Create__GivenFrequencyDifferentFromTargetPlan__RejectsRule()
    {
        var fixture = CreateFixture();
        var command = ValidCommand(fixture) with
        {
            Conditions = new Dictionary<string, string>
            {
                [OnboardingQuestionCatalog.TrainingFrequency] = "4"
            }
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(command, CancellationToken.None));

        Assert.Contains("frequency", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.RuleRepository.DidNotReceive().AddAsync(
            Arg.Any<MatchingRule>(), Arg.Any<CancellationToken>());
    }

    private static Fixture CreateFixture(bool published = true)
    {
        var ruleRepository = Substitute.For<IMatchingRuleRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var plan = published ? CreatePublishedPlan() : WorkoutPlan.Create(
            "Draft", Difficulty.Beginner, 6, 3);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        return new Fixture(
            new CreateMatchingRuleCommandHandler(ruleRepository, planRepository),
            ruleRepository,
            planRepository,
            plan);
    }

    private static CreateMatchingRuleCommand ValidCommand(Fixture fixture) => new(
        2,
        new Dictionary<string, string>
        {
            [OnboardingQuestionCatalog.FitnessLevel] = "Beginner"
        },
        fixture.Plan.Id);

    private static WorkoutPlan CreatePublishedPlan()
    {
        var plan = WorkoutPlan.Create("Strength", Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }

    private sealed record Fixture(
        CreateMatchingRuleCommandHandler Handler,
        IMatchingRuleRepository RuleRepository,
        IWorkoutPlanRepository PlanRepository,
        WorkoutPlan Plan);
}
