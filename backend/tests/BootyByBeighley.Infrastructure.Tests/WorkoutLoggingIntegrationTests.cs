using System.Net;
using BootyByBeighley.Application.Features.WorkoutLogging.Commands;
using Microsoft.EntityFrameworkCore;

namespace BootyByBeighley.Infrastructure.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class WorkoutLoggingIntegrationTests(ApiIntegrationTestFixture fixture)
    : ApiIntegrationTestBase(fixture)
{
    [DockerFact]
    public async Task CompleteWorkout__WhenOperationIsRetried__ShouldCreateOneLogAndOnePersonalRecord()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        using var student = Fixture.CreateClient();
        var user = await student.RegisterAndLoginAsync();
        var enrollment = await IntegrationScenarioData.AssignAsync(coach, user.Id, plan);
        var operationId = Guid.NewGuid();
        var request = IntegrationScenarioData.CompleteRequest(operationId, plan.WorkoutMovementId, 40m);
        var path = $"/api/v1/my/plan-enrollments/{enrollment.Id}/workouts/{plan.WorkoutId}/complete";

        using var first = await student.PostAsJsonAsync(path, request);
        first.EnsureSuccessStatusCode();
        var firstResult = await student.ReadAsync<WorkoutLogEntryDto>(first);
        using var retry = await student.PostAsJsonAsync(path, request);
        retry.EnsureSuccessStatusCode();
        var retryResult = await student.ReadAsync<WorkoutLogEntryDto>(retry);
        var persisted = await ReadCompletionStateAsync(user.Id, operationId);

        Assert.Equal((firstResult.Id, 1, 1), (retryResult.Id, persisted.LogCount, persisted.PersonalRecordCount));
    }

    [DockerFact]
    public async Task MarkWorkoutMissed__WhenEnrollmentBelongsToAnotherStudent__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        using var ownerClient = Fixture.CreateClient();
        var owner = await ownerClient.RegisterAndLoginAsync();
        using var attackerClient = Fixture.CreateClient();
        await attackerClient.RegisterAndLoginAsync();
        var enrollment = await IntegrationScenarioData.AssignAsync(coach, owner.Id, plan);

        using var response = await attackerClient.PostAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{enrollment.Id}/workouts/{plan.WorkoutId}/missed",
            new
            {
                Reason = "Not mine",
                Notes = (string?)null,
                OperationId = Guid.NewGuid(),
                ScheduledDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [DockerFact]
    public async Task SubmitWorkoutFeedback__WhenLogBelongsToAnotherStudent__ShouldReturnForbidden()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        using var ownerClient = Fixture.CreateClient();
        var owner = await ownerClient.RegisterAndLoginAsync();
        using var attackerClient = Fixture.CreateClient();
        await attackerClient.RegisterAndLoginAsync();
        var enrollment = await IntegrationScenarioData.AssignAsync(coach, owner.Id, plan);
        using var completion = await ownerClient.PostAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{enrollment.Id}/workouts/{plan.WorkoutId}/complete",
            IntegrationScenarioData.CompleteRequest(Guid.NewGuid(), plan.WorkoutMovementId, 18m));
        completion.EnsureSuccessStatusCode();
        var log = await ownerClient.ReadAsync<WorkoutLogEntryDto>(completion);

        using var response = await attackerClient.PostAsJsonAsync(
            $"/api/v1/my/workout-logs/{log.Id}/feedback",
            new { DifficultyRating = 4, Comment = "Not my workout" });
        var feedbackCount = await CountFeedbackAsync(log.Id);

        Assert.Equal((HttpStatusCode.Forbidden, 0), (response.StatusCode, feedbackCount));
    }

    private async Task<(int LogCount, int PersonalRecordCount)> ReadCompletionStateAsync(
        Guid studentId,
        Guid operationId)
    {
        (int, int) state = default;
        await Fixture.WithDbAsync(async context => state = (
            await context.WorkoutLogEntries.CountAsync(entry =>
                entry.UserId == studentId && entry.OperationId == operationId),
            await context.PersonalRecords.CountAsync(record => record.UserId == studentId)));
        return state;
    }

    private async Task<int> CountFeedbackAsync(Guid workoutLogEntryId)
    {
        var count = 0;
        await Fixture.WithDbAsync(async context => count = await context.WorkoutFeedback.CountAsync(
            feedback => feedback.WorkoutLogEntryId == workoutLogEntryId));
        return count;
    }
}
