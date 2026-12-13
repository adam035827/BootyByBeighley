using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Domain.Users;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class AcceptPhaseRecommendationTests
{
    [Fact]
    public async Task Accept__GivenApprovedDifferentPlan__SchedulesAfterCurrentEnd()
    {
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var currentPlan = CreatePlan("Foundation");
        var nextPlan = CreatePlan("Build");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var source = PlanEnrollment.Create(
            student.Id,
            currentPlan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            currentPlan.DurationWeeks,
            today.AddDays(-32).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var submission = OnboardingSubmission.Create(
            student.Id,
            Guid.NewGuid(),
            "{}",
            JsonSerializer.Serialize(new List<DayOfWeek>
            {
                DayOfWeek.Monday,
                DayOfWeek.Wednesday,
                DayOfWeek.Friday
            }),
            DateTime.UtcNow,
            source.Id);
        submission.RequestPhaseCoachApproval(nextPlan.Id, null);
        submission.ApprovePhaseRecommendation(nextPlan.Id, Guid.NewGuid(), DateTime.UtcNow);
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        onboardingRepository.GetByIdAsync(submission.Id, Arg.Any<CancellationToken>()).Returns(submission);
        enrollmentRepository.GetByIdAsync(source.Id, Arg.Any<CancellationToken>()).Returns(source);
        planRepository.GetByIdAsync(nextPlan.Id, Arg.Any<CancellationToken>()).Returns(nextPlan);
        var handler = new AcceptPhaseRecommendationCommandHandler(
            onboardingRepository, enrollmentRepository, planRepository);

        var result = await handler.ExecuteAsync(
            new AcceptPhaseRecommendationCommand(student.Id, submission.Id),
            CancellationToken.None);

        Assert.Equal(nextPlan.Id, result.PlanId);
        Assert.Equal(DateOnly.FromDateTime(source.PlannedEndDate).AddDays(1), DateOnly.FromDateTime(result.StartDate));
        Assert.Equal(PlanEnrollmentStatus.Active, source.Status);
        Assert.Equal(OnboardingSubmissionStatus.Matched, submission.Status);
        await onboardingRepository.Received(1).ResolveCoachReviewAsync(
            submission,
            Arg.Is<PlanEnrollment?>(enrollment => enrollment != null && enrollment.Id == result.Id),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accept__GivenAnotherStudent__RejectsWithoutSaving()
    {
        var owner = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var submission = OnboardingSubmission.Create(
            owner.Id,
            Guid.NewGuid(),
            "{}",
            "[1,3,5]",
            DateTime.UtcNow,
            Guid.NewGuid());
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        onboardingRepository.GetByIdAsync(submission.Id, Arg.Any<CancellationToken>()).Returns(submission);
        var handler = new AcceptPhaseRecommendationCommandHandler(
            onboardingRepository,
            Substitute.For<IPlanEnrollmentRepository>(),
            Substitute.For<IWorkoutPlanRepository>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => handler.ExecuteAsync(
            new AcceptPhaseRecommendationCommand(Guid.NewGuid(), submission.Id),
            CancellationToken.None));
        await onboardingRepository.DidNotReceiveWithAnyArgs().ResolveCoachReviewAsync(
            default!, default, default, default, default, default);
    }

    private static WorkoutPlan CreatePlan(string name)
    {
        var plan = WorkoutPlan.Create(name, Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }
}
