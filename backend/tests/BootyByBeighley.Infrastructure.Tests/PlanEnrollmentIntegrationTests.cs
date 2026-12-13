using System.Net;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using Microsoft.EntityFrameworkCore;

namespace BootyByBeighley.Infrastructure.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class PlanEnrollmentIntegrationTests(ApiIntegrationTestFixture fixture)
    : ApiIntegrationTestBase(fixture)
{
    [DockerFact]
    public async Task PlanEnrollment__WhenCoachUsesLifecycleEndpoints__ShouldTransitionActivePausedActiveCompleted()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        using var studentClient = Fixture.CreateClient();
        var student = await studentClient.RegisterAndLoginAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        var enrollment = await IntegrationScenarioData.AssignAsync(coach, student.Id, plan);

        var statuses = new List<string> { enrollment.Status };
        foreach (var action in new[] { "pause", "resume", "complete" })
        {
            using var response = await coach.PostAsJsonAsync(
                $"/api/v1/plan-enrollments/{enrollment.Id}/{action}",
                null);
            response.EnsureSuccessStatusCode();
            statuses.Add((await coach.ReadAsync<PlanEnrollmentLifecycleDto>(response)).Status);
        }

        Assert.Equal(["Active", "Paused", "Active", "Completed"], statuses);
    }

    [DockerFact]
    public async Task SwapPlanEnrollment__WhenCoachChoosesAnotherPlan__ShouldPreserveTheSourceAsHistory()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        using var studentClient = Fixture.CreateClient();
        var student = await studentClient.RegisterAndLoginAsync();
        var sourcePlan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach, frequency: 3);
        var targetPlan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach, frequency: 4);
        var source = await IntegrationScenarioData.AssignAsync(coach, student.Id, sourcePlan);

        using var response = await coach.PutAsJsonAsync(
            $"/api/v1/plan-enrollments/{source.Id}/swap",
            new
            {
                WorkoutPlanId = targetPlan.PlanId,
                SelectedTrainingDays = IntegrationScenarioData.TrainingDays(4, includeToday: true),
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        response.EnsureSuccessStatusCode();
        var replacement = await coach.ReadAsync<PlanEnrollmentDto>(response);

        var state = await ReadEnrollmentStateAsync(source.Id, replacement.Id);
        Assert.Equal((PlanEnrollmentStatus.Archived, PlanEnrollmentStatus.Active), state);
    }

    [DockerFact]
    public async Task UpdateTrainingDays__WhenEnrollmentBelongsToAnotherStudent__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        using var ownerClient = Fixture.CreateClient();
        var owner = await ownerClient.RegisterAndLoginAsync();
        using var attackerClient = Fixture.CreateClient();
        await attackerClient.RegisterAndLoginAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        var enrollment = await IntegrationScenarioData.AssignAsync(coach, owner.Id, plan);

        using var response = await attackerClient.PutAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{enrollment.Id}/training-days",
            new { SelectedTrainingDays = IntegrationScenarioData.TrainingDays(plan.Frequency, false) });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task UpdateTrainingDays__WhenEnrollmentHasHistory__ShouldArchiveAndPreserveWorkoutHistory()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        using var studentClient = Fixture.CreateClient();
        var student = await studentClient.RegisterAndLoginAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        var original = await IntegrationScenarioData.AssignAsync(coach, student.Id, plan);
        using var completion = await studentClient.PostAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{original.Id}/workouts/{plan.WorkoutId}/complete",
            IntegrationScenarioData.CompleteRequest(Guid.NewGuid(), plan.WorkoutMovementId, 20m));
        completion.EnsureSuccessStatusCode();

        using var response = await studentClient.PutAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{original.Id}/training-days",
            new { SelectedTrainingDays = IntegrationScenarioData.TrainingDays(plan.Frequency, false) });
        response.EnsureSuccessStatusCode();
        var replacement = await studentClient.ReadAsync<PlanEnrollmentDto>(response);

        var historyState = await ReadHistoryStateAsync(original.Id, replacement.Id);
        Assert.Equal((PlanEnrollmentStatus.Archived, PlanEnrollmentStatus.Active, 1, original.Id), historyState);
    }

    private async Task<(PlanEnrollmentStatus, PlanEnrollmentStatus)> ReadEnrollmentStateAsync(
        Guid originalId,
        Guid replacementId)
    {
        (PlanEnrollmentStatus, PlanEnrollmentStatus) state = default;
        await Fixture.WithDbAsync(async context =>
        {
            var original = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == originalId);
            var replacement = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == replacementId);
            state = (original.Status, replacement.Status);
        });
        return state;
    }

    private async Task<(PlanEnrollmentStatus, PlanEnrollmentStatus, int, Guid)> ReadHistoryStateAsync(
        Guid originalId,
        Guid replacementId)
    {
        (PlanEnrollmentStatus, PlanEnrollmentStatus, int, Guid) state = default;
        await Fixture.WithDbAsync(async context =>
        {
            var original = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == originalId);
            var replacement = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == replacementId);
            var log = await context.WorkoutLogEntries.AsNoTracking().SingleAsync(item => item.PlanEnrollmentId == originalId);
            state = (original.Status, replacement.Status, await context.WorkoutLogEntries.CountAsync(), log.PlanEnrollmentId);
        });
        return state;
    }
}
