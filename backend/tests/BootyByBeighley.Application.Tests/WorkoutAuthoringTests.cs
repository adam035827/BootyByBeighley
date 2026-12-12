using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutPlans.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.Movements;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class WorkoutAuthoringTests
{
    [Fact]
    public async Task AddWorkout__GivenDraftPlan__ShouldAppendAndPersistWorkout()
    {
        var repository = Substitute.For<IWorkoutPlanRepository>();
        var plan = WorkoutPlan.Create("Plan", Difficulty.Beginner, 4, 3);
        repository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var handler = new AddWorkoutToPlanCommandHandler(repository);

        var result = await handler.ExecuteAsync(
            new AddWorkoutToPlanCommand(plan.Id, "Day 1", "Foundation", 45),
            CancellationToken.None);

        Assert.Equal("Day 1", result.Name);
        Assert.Equal(0, result.Order);
        Assert.Single(plan.Workouts);
        await repository.Received(1).UpdateAsync(plan, CancellationToken.None);
    }

    [Fact]
    public async Task AddMovement__GivenExistingMovement__ShouldAppendPrescription()
    {
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var movementRepository = Substitute.For<IMovementRepository>();
        var plan = WorkoutPlan.Create("Plan", Difficulty.Beginner, 4, 3);
        var workout = plan.AddWorkout("Day 1", 45);
        var movement = Movement.Create("Squat", 3, 10, "Controlled squat", 60);
        planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        movementRepository.GetByIdAsync(movement.Id, Arg.Any<CancellationToken>()).Returns(movement);
        var handler = new AddMovementToWorkoutCommandHandler(planRepository, movementRepository);

        var result = await handler.ExecuteAsync(
            new AddMovementToWorkoutCommand(plan.Id, workout.Id, movement.Id, 4, 8, 90),
            CancellationToken.None);

        Assert.Equal("Squat", result.MovementName);
        Assert.Equal(4, result.PrescribedSets);
        Assert.Single(workout.Movements);
        await planRepository.Received(1).UpdateAsync(plan, CancellationToken.None);
    }

    [Fact]
    public void MoveWorkout__GivenTwoWorkouts__ShouldSwapOrders()
    {
        var plan = WorkoutPlan.Create("Plan", Difficulty.Beginner, 4, 3);
        var first = plan.AddWorkout("Day 1", 45);
        var second = plan.AddWorkout("Day 2", 50);

        plan.MoveWorkout(second.Id, -1);

        Assert.Equal(0, second.Order);
        Assert.Equal(1, first.Order);
    }

    [Fact]
    public void PublishedPlan__GivenAuthoringAttempt__ShouldRejectMutation()
    {
        var plan = WorkoutPlan.Create("Plan", Difficulty.Beginner, 4, 3);
        var workout = plan.AddWorkout("Day 1", 45);
        var movement = Movement.Create("Squat", 3, 10, "Controlled squat", 60);
        workout.AddMovement(movement.Id, 3, 10, 60);
        plan.Publish();

        Assert.Throws<InvalidOperationException>(() => plan.AddWorkout("Day 2", 50));
    }
}
