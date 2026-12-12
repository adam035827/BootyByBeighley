using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutPlans.Commands;
using BootyByBeighley.Application.Features.WorkoutPlans.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class WorkoutPlanQueryHandlerTests
{
    [Fact]
    public async Task GetPlansForCoach__GivenDraftAndPublishedPlans__ShouldReturnPublicationState()
    {
        var workoutPlanRepository = Substitute.For<IWorkoutPlanRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var draftPlan = WorkoutPlan.Create("Draft", Difficulty.Beginner, 4, 3);
        var publishedPlanId = Guid.NewGuid();
        var publishedWorkout = Workout.Create(publishedPlanId, "Workout 1", 0, 45);
        publishedWorkout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        var publishedPlan = WorkoutPlan.Reconstitute(
            publishedPlanId,
            "Published",
            null,
            Difficulty.Intermediate,
            6,
            4,
            null,
            [publishedWorkout],
            true,
            DateTime.UtcNow,
            DateTime.UtcNow);
        workoutPlanRepository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns([draftPlan, publishedPlan]);
        enrollmentRepository.GetEnrolledCountByPlanAsync(
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns(0);
        var handler = new GetWorkoutPlansForCoachQueryHandler(
            workoutPlanRepository,
            enrollmentRepository);

        var result = await handler.ExecuteAsync(
            new GetWorkoutPlansForCoachQuery(),
            CancellationToken.None);

        Assert.False(result.Single(plan => plan.Id == draftPlan.Id).IsPublished);
        Assert.True(result.Single(plan => plan.Id == publishedPlan.Id).IsPublished);
        Assert.Equal(0, result.Single(plan => plan.Id == draftPlan.Id).WorkoutCount);
        Assert.Equal(1, result.Single(plan => plan.Id == publishedPlan.Id).WorkoutCount);
    }

    [Fact]
    public void Publish__GivenPlanWithoutWorkouts__ShouldRejectPublication()
    {
        var plan = WorkoutPlan.Create("Empty plan", Difficulty.Beginner, 4, 3);

        var exception = Assert.Throws<InvalidOperationException>(() => plan.Publish());

        Assert.Contains("at least one workout", exception.Message);
        Assert.False(plan.IsPublished);
    }

    [Fact]
    public async Task PublishHandler__GivenPlanWithoutWorkouts__ShouldReturnFalse()
    {
        var workoutPlanRepository = Substitute.For<IWorkoutPlanRepository>();
        var plan = WorkoutPlan.Create("Empty plan", Difficulty.Beginner, 4, 3);
        workoutPlanRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>())
            .Returns(plan);
        var handler = new PublishWorkoutPlanCommandHandler(workoutPlanRepository);

        var result = await handler.ExecuteAsync(
            new PublishWorkoutPlanCommand(plan.Id),
            CancellationToken.None);

        Assert.False(result);
        await workoutPlanRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }
}
