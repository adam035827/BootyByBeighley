using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.WorkoutPlans.Queries;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Domain.WorkoutLogs;
using Microsoft.EntityFrameworkCore;

namespace BootyByBeighley.Infrastructure.Tests;

public sealed record PublishedPlanScenario(
    Guid PlanId,
    int Frequency,
    Guid WorkoutId,
    Guid WorkoutMovementId,
    Guid MovementId);

public static class IntegrationScenarioData
{
    public static async Task<PublishedPlanScenario> PublishPlanAsync(
        ApiIntegrationTestFixture fixture,
        ApiClient coach,
        int frequency = 3)
    {
        using var plansResponse = await coach.GetAsync("/api/v1/coach/plans");
        plansResponse.EnsureSuccessStatusCode();
        var plans = await coach.ReadAsync<List<WorkoutPlanItemDto>>(plansResponse);
        var plan = plans.First(candidate => candidate.TrainingFrequencyDaysPerWeek == frequency);

        if (!plan.IsPublished)
        {
            using var publishResponse = await coach.PutAsJsonAsync(
                $"/api/v1/workout-plans/{plan.Id}/publish",
                new { });
            publishResponse.EnsureSuccessStatusCode();
        }

        PublishedPlanScenario? scenario = null;
        await fixture.WithDbAsync(async context =>
        {
            var persisted = await context.WorkoutPlans
                .AsNoTracking()
                .Include(candidate => candidate.Workouts)
                .ThenInclude(workout => workout.Movements)
                .SingleAsync(candidate => candidate.Id == plan.Id);
            var workout = persisted.Workouts.OrderBy(candidate => candidate.Order).First();
            var prescription = workout.Movements.OrderBy(candidate => candidate.Order).First();
            scenario = new PublishedPlanScenario(
                persisted.Id,
                persisted.TrainingFrequencyDaysPerWeek,
                workout.Id,
                prescription.Id,
                prescription.MovementId);
        });

        return scenario!;
    }

    public static async Task<PlanEnrollmentDto> AssignAsync(
        ApiClient coach,
        Guid studentId,
        PublishedPlanScenario plan,
        List<DayOfWeek>? days = null,
        DateOnly? startDate = null)
    {
        days ??= TrainingDays(plan.Frequency, includeToday: true);
        startDate ??= DateOnly.FromDateTime(DateTime.UtcNow);

        using var response = await coach.PostAsJsonAsync(
            "/api/v1/plan-enrollments",
            new EnrollStudentToPlanCommand(studentId, plan.PlanId, days, startDate.Value));
        response.EnsureSuccessStatusCode();
        return await coach.ReadAsync<PlanEnrollmentDto>(response);
    }

    public static List<DayOfWeek> TrainingDays(int count, bool includeToday)
    {
        var today = DateTime.UtcNow.DayOfWeek;
        var candidates = Enumerable.Range(includeToday ? 0 : 1, 7)
            .Select(offset => (DayOfWeek)(((int)today + offset) % 7))
            .Distinct()
            .Take(count)
            .ToList();
        return candidates;
    }

    public static Dictionary<string, string> Answers(int frequency = 3) => new()
    {
        [OnboardingQuestionCatalog.FitnessLevel] = "Beginner",
        [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength",
        [OnboardingQuestionCatalog.TrainingFrequency] = frequency.ToString(),
        [OnboardingQuestionCatalog.Limitations] = "None",
        [OnboardingQuestionCatalog.Equipment] = "Full gym"
    };

    public static object CompleteRequest(Guid operationId, Guid workoutMovementId, decimal weight) => new
    {
        LoggedSets = new[]
        {
            new
            {
                WorkoutMovementId = workoutMovementId,
                SetNumber = 1,
                RepsCompleted = 5,
                WeightUsed = weight,
                DurationSeconds = (int?)null
            }
        },
        Notes = "Integration completion",
        CompletedAt = DateTime.UtcNow,
        OperationId = operationId,
        ScheduledDate = DateOnly.FromDateTime(DateTime.UtcNow)
    };
}
