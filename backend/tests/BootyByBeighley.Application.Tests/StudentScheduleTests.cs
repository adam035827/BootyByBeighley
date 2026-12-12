using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutScheduling.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class StudentScheduleTests
{
    [Fact]
    public async Task Schedule__GivenMultiplePlansDueToday__ReturnsEveryOccurrenceAndCurrentStatus()
    {
        var studentId = Guid.NewGuid();
        var start = new DateTime(2026, 11, 23, 0, 0, 0, DateTimeKind.Utc);
        var requestedDate = new DateOnly(2026, 12, 7);
        var strength = CreatePlan("Strength", "Lower Body", "Upper Body");
        var conditioning = CreatePlan("Conditioning", "Intervals");
        var strengthEnrollment = PlanEnrollment.Create(
            studentId,
            strength.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday],
            4,
            start);
        var conditioningEnrollment = PlanEnrollment.Create(
            studentId,
            conditioning.Id,
            [DayOfWeek.Monday],
            4,
            start);
        var completed = WorkoutLogEntry.CreateCompleted(
            studentId,
            strength.Workouts.OrderBy(workout => workout.Order).First().Id,
            strengthEnrollment.Id,
            [WorkoutLogSetEntry.Create(Guid.Empty, Guid.NewGuid(), 1, 8)],
            requestedDate);
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([strengthEnrollment, conditioningEnrollment]);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(strength.Id, Arg.Any<CancellationToken>())
            .Returns(strength);
        planRepository.GetByIdWithWorkoutsAsync(conditioning.Id, Arg.Any<CancellationToken>())
            .Returns(conditioning);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([completed]);
        var handler = new GetStudentScheduleQueryHandler(
            enrollmentRepository,
            planRepository,
            logRepository);

        var result = await handler.ExecuteAsync(
            new GetStudentScheduleQuery(studentId, requestedDate),
            CancellationToken.None);

        Assert.True(result.HasWorkoutToday);
        Assert.Equal(2, result.Workouts.Count);
        Assert.Contains(result.Workouts, workout =>
            workout.PlanName == "Strength" &&
            workout.WorkoutName == "Lower Body" &&
            workout.Status == "Completed");
        Assert.Contains(result.Workouts, workout => workout.PlanName == "Conditioning");
    }

    [Fact]
    public async Task Schedule__GivenNoWorkoutToday__ReturnsTheEarliestUpcomingTrainingDate()
    {
        var studentId = Guid.NewGuid();
        var plan = CreatePlan("Strength", "Lower Body");
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday],
            4,
            new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([enrollment]);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([]);
        var handler = new GetStudentScheduleQueryHandler(
            enrollmentRepository,
            planRepository,
            logRepository);

        var result = await handler.ExecuteAsync(
            new GetStudentScheduleQuery(studentId, new DateOnly(2026, 12, 8)),
            CancellationToken.None);

        Assert.False(result.HasWorkoutToday);
        var workout = Assert.Single(result.Workouts);
        Assert.Equal(new DateOnly(2026, 12, 9), workout.ScheduledDate);
    }

    [Fact]
    public async Task Schedule__GivenExpiredEnrollment__ReturnsNoWorkouts()
    {
        var studentId = Guid.NewGuid();
        var plan = CreatePlan("Strength", "Lower Body");
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday],
            1,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([enrollment]);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>()).Returns([]);
        var handler = new GetStudentScheduleQueryHandler(
            enrollmentRepository,
            planRepository,
            logRepository);

        var result = await handler.ExecuteAsync(
            new GetStudentScheduleQuery(studentId, new DateOnly(2026, 12, 9)),
            CancellationToken.None);

        Assert.False(result.HasWorkoutToday);
        Assert.Empty(result.Workouts);
        await planRepository.DidNotReceive()
            .GetByIdWithWorkoutsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Schedule__GivenNoRemainingTrainingDayInWindow__ReturnsNoCandidate()
    {
        var studentId = Guid.NewGuid();
        var plan = CreatePlan("Strength", "Lower Body");
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Tuesday],
            1,
            new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns([enrollment]);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>()).Returns([]);
        var handler = new GetStudentScheduleQueryHandler(
            enrollmentRepository,
            planRepository,
            logRepository);

        var result = await handler.ExecuteAsync(
            new GetStudentScheduleQuery(studentId, new DateOnly(2026, 12, 9)),
            CancellationToken.None);

        Assert.False(result.HasWorkoutToday);
        Assert.Empty(result.Workouts);
        Assert.Null(enrollment.GetNextTrainingDate(new DateOnly(2026, 12, 9)));
    }

    [Fact]
    public void Enrollment__GivenRecurringTrainingDays__CyclesOrderedWorkoutIndex()
    {
        var enrollment = PlanEnrollment.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [DayOfWeek.Monday, DayOfWeek.Wednesday],
            4,
            new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));

        Assert.Equal(0, enrollment.GetScheduledWorkoutIndex(new DateOnly(2026, 12, 7), 2));
        Assert.Equal(1, enrollment.GetScheduledWorkoutIndex(new DateOnly(2026, 12, 9), 2));
        Assert.Equal(0, enrollment.GetScheduledWorkoutIndex(new DateOnly(2026, 12, 14), 2));
        Assert.Null(enrollment.GetScheduledWorkoutIndex(new DateOnly(2026, 12, 8), 2));
    }

    private static WorkoutPlan CreatePlan(string planName, params string[] workoutNames)
    {
        var plan = WorkoutPlan.Create(planName, Difficulty.Beginner, 4, 3);
        foreach (var workoutName in workoutNames)
        {
            var workout = plan.AddWorkout(workoutName, 35);
            workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        }

        plan.Publish();
        return plan;
    }
}
