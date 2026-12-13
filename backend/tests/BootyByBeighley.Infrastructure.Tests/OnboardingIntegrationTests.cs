using System.Net;
using BootyByBeighley.Application.Features.Onboarding;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using Microsoft.EntityFrameworkCore;

namespace BootyByBeighley.Infrastructure.Tests;

[Collection(IntegrationTestCollection.Name)]
public sealed class OnboardingIntegrationTests(ApiIntegrationTestFixture fixture)
    : ApiIntegrationTestBase(fixture)
{
    [DockerFact]
    public async Task SubmitOnboarding__WhenOperationIsRetried__ShouldReplayResultAndKeepOneSubmission()
    {
        await PrepareAsync();
        using var student = Fixture.CreateClient();
        var user = await student.RegisterAndLoginAsync();
        var operationId = Guid.NewGuid();
        var request = new
        {
            OperationId = operationId,
            Answers = IntegrationScenarioData.Answers(),
            SelectedTrainingDays = IntegrationScenarioData.TrainingDays(3, true)
        };
        using var first = await student.PostAsJsonAsync("/api/v1/my/onboarding", request);
        first.EnsureSuccessStatusCode();
        var firstResult = await student.ReadAsync<OnboardingSubmissionDto>(first);

        using var retry = await student.PostAsJsonAsync("/api/v1/my/onboarding", request);
        retry.EnsureSuccessStatusCode();
        var retryResult = await student.ReadAsync<OnboardingSubmissionDto>(retry);
        var count = await CountSubmissionsAsync(user.Id, operationId);

        Assert.Equal((firstResult.SubmissionId, 1), (retryResult.SubmissionId, count));
    }

    [DockerFact]
    public async Task MatchingRuleCrud__WhenCoachCreatesUpdatesAndDeactivates__ShouldPersistInactiveRule()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        using var create = await coach.PostAsJsonAsync(
            "/api/v1/coach/matching-rules",
            new
            {
                Priority = 10,
                Conditions = IntegrationScenarioData.Answers(plan.Frequency),
                TargetWorkoutPlanId = plan.PlanId
            });
        create.EnsureSuccessStatusCode();
        var created = await coach.ReadAsync<MatchingRuleDto>(create);
        using var update = await coach.PutAsJsonAsync(
            $"/api/v1/coach/matching-rules/{created.Id}",
            new
            {
                Priority = 20,
                Conditions = new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.FitnessLevel] = "Beginner",
                    [OnboardingQuestionCatalog.TrainingFrequency] = plan.Frequency.ToString()
                },
                TargetWorkoutPlanId = plan.PlanId
            });
        update.EnsureSuccessStatusCode();
        using var deactivate = await coach.PostAsJsonAsync(
            $"/api/v1/coach/matching-rules/{created.Id}/deactivate",
            null);
        deactivate.EnsureSuccessStatusCode();

        var persisted = await ReadRuleStateAsync(created.Id);
        Assert.Equal((20, false), persisted);
    }

    [DockerFact]
    public async Task CoachReview__WhenSubmissionNeedsReview__ShouldAllowManualCompatibleAssignment()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        using var student = Fixture.CreateClient();
        await student.RegisterAndLoginAsync();
        using var submissionResponse = await student.PostAsJsonAsync(
            "/api/v1/my/onboarding",
            new
            {
                OperationId = Guid.NewGuid(),
                Answers = IntegrationScenarioData.Answers(plan.Frequency),
                SelectedTrainingDays = IntegrationScenarioData.TrainingDays(plan.Frequency, true)
            });
        submissionResponse.EnsureSuccessStatusCode();
        var submission = await student.ReadAsync<OnboardingSubmissionDto>(submissionResponse);
        using var queue = await coach.GetAsync("/api/v1/coach/onboarding-reviews");
        queue.EnsureSuccessStatusCode();

        using var assignment = await coach.PostAsJsonAsync(
            $"/api/v1/coach/onboarding-reviews/{submission.SubmissionId}/assign",
            new
            {
                TargetWorkoutPlanId = plan.PlanId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow)
            });
        assignment.EnsureSuccessStatusCode();
        var result = await coach.ReadAsync<OnboardingReviewAssignmentDto>(assignment);
        Assert.NotNull(result.Enrollment);

        var state = await ReadReviewAssignmentStateAsync(submission.SubmissionId, result.Enrollment.Id);
        Assert.Equal((OnboardingSubmissionStatus.Matched, PlanEnrollmentStatus.Active), state);
    }

    [DockerFact]
    public async Task OnboardingRetake__WhenScheduleChangesAfterWorkout__ShouldPreserveHistoryAndReplaceEnrollment()
    {
        await PrepareAsync();
        using var coach = Fixture.CreateClient();
        await coach.LoginCoachAsync();
        var plan = await IntegrationScenarioData.PublishPlanAsync(Fixture, coach);
        var answers = IntegrationScenarioData.Answers(plan.Frequency);
        using var rule = await coach.PostAsJsonAsync(
            "/api/v1/coach/matching-rules",
            new
            {
                Priority = 1,
                Conditions = answers,
                TargetWorkoutPlanId = plan.PlanId
            });
        rule.EnsureSuccessStatusCode();
        using var student = Fixture.CreateClient();
        var user = await student.RegisterAndLoginAsync();
        using var initial = await student.PostAsJsonAsync(
            "/api/v1/my/onboarding",
            new
            {
                OperationId = Guid.NewGuid(),
                Answers = answers,
                SelectedTrainingDays = IntegrationScenarioData.TrainingDays(plan.Frequency, true)
            });
        initial.EnsureSuccessStatusCode();
        var initialResult = await student.ReadAsync<OnboardingSubmissionDto>(initial);
        var originalEnrollmentId = initialResult.Enrollment!.Id;
        using var completion = await student.PostAsJsonAsync(
            $"/api/v1/my/plan-enrollments/{originalEnrollmentId}/workouts/{plan.WorkoutId}/complete",
            IntegrationScenarioData.CompleteRequest(Guid.NewGuid(), plan.WorkoutMovementId, 25m));
        completion.EnsureSuccessStatusCode();

        using var retake = await student.PostAsJsonAsync(
            "/api/v1/my/onboarding",
            new
            {
                OperationId = Guid.NewGuid(),
                Answers = answers,
                SelectedTrainingDays = IntegrationScenarioData.TrainingDays(plan.Frequency, false)
            });
        retake.EnsureSuccessStatusCode();
        var retakeResult = await student.ReadAsync<OnboardingSubmissionDto>(retake);

        var state = await ReadReconciliationStateAsync(
            user.Id,
            originalEnrollmentId,
            retakeResult.Enrollment!.Id);
        Assert.Equal((PlanEnrollmentStatus.Archived, PlanEnrollmentStatus.Active, 1, originalEnrollmentId), state);
    }

    private async Task<int> CountSubmissionsAsync(Guid studentId, Guid operationId)
    {
        var count = 0;
        await Fixture.WithDbAsync(async context => count = await context.OnboardingSubmissions.CountAsync(
            submission => submission.UserId == studentId && submission.OperationId == operationId));
        return count;
    }

    private async Task<(int Priority, bool IsActive)> ReadRuleStateAsync(Guid ruleId)
    {
        (int, bool) state = default;
        await Fixture.WithDbAsync(async context =>
        {
            var rule = await context.MatchingRules.AsNoTracking().SingleAsync(item => item.Id == ruleId);
            state = (rule.Priority, rule.IsActive);
        });
        return state;
    }

    private async Task<(OnboardingSubmissionStatus, PlanEnrollmentStatus)> ReadReviewAssignmentStateAsync(
        Guid submissionId,
        Guid enrollmentId)
    {
        (OnboardingSubmissionStatus, PlanEnrollmentStatus) state = default;
        await Fixture.WithDbAsync(async context =>
        {
            var submission = await context.OnboardingSubmissions.AsNoTracking().SingleAsync(item => item.Id == submissionId);
            var enrollment = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == enrollmentId);
            state = (submission.Status, enrollment.Status);
        });
        return state;
    }

    private async Task<(PlanEnrollmentStatus, PlanEnrollmentStatus, int, Guid)> ReadReconciliationStateAsync(
        Guid studentId,
        Guid originalEnrollmentId,
        Guid replacementEnrollmentId)
    {
        (PlanEnrollmentStatus, PlanEnrollmentStatus, int, Guid) state = default;
        await Fixture.WithDbAsync(async context =>
        {
            var original = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == originalEnrollmentId);
            var replacement = await context.PlanEnrollments.AsNoTracking().SingleAsync(item => item.Id == replacementEnrollmentId);
            var log = await context.WorkoutLogEntries.AsNoTracking().SingleAsync(item => item.UserId == studentId);
            state = (original.Status, replacement.Status, await context.WorkoutLogEntries.CountAsync(item => item.UserId == studentId), log.PlanEnrollmentId);
        });
        return state;
    }
}
