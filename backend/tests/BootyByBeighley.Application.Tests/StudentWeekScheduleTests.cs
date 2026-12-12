using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutScheduling.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class StudentWeekScheduleTests
{
    [Fact]
    public async Task WeekSchedule__GivenMultiplePlansAndStatuses__ReturnsEveryInRangeOccurrence()
    {
        var studentId = Guid.NewGuid();
        var strength = CreatePlan("Strength", "Lower Body", "Upper Body");
        var conditioning = CreatePlan("Conditioning", "Intervals");
        var shortPlan = CreatePlan("Short plan", "Mobility");
        var pausedPlan = CreatePlan("Paused", "Paused workout");
        var strengthEnrollment = PlanEnrollment.Create(
            studentId,
            strength.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday],
            4,
            new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc));
        var conditioningEnrollment = PlanEnrollment.Create(
            studentId,
            conditioning.Id,
            [DayOfWeek.Friday],
            4,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var shortEnrollment = PlanEnrollment.Create(
            studentId,
            shortPlan.Id,
            [DayOfWeek.Tuesday],
            1,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var pausedEnrollment = PlanEnrollment.Create(
            studentId,
            pausedPlan.Id,
            [DayOfWeek.Sunday],
            4,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        pausedEnrollment.Pause();
        var completed = WorkoutLogEntry.CreateCompleted(
            studentId,
            strength.Workouts.OrderBy(workout => workout.Order).First().Id,
            strengthEnrollment.Id,
            [WorkoutLogSetEntry.Create(Guid.Empty, Guid.NewGuid(), 1, 8)],
            new DateOnly(2026, 12, 7));
        var missed = WorkoutLogEntry.CreateMissed(
            studentId,
            conditioning.Workouts.Single().Id,
            conditioningEnrollment.Id,
            Guid.NewGuid(),
            new DateOnly(2026, 12, 11),
            "Rest day");
        var fixture = CreateFixture(
            studentId,
            [strengthEnrollment, conditioningEnrollment, shortEnrollment, pausedEnrollment],
            [strength, conditioning, shortPlan, pausedPlan],
            [completed, missed]);

        var result = await fixture.Handler.ExecuteAsync(
            new GetStudentWeekScheduleQuery(
                studentId,
                new DateOnly(2026, 12, 7),
                new DateOnly(2026, 12, 13)),
            CancellationToken.None);

        Assert.Equal(7, result.Days.Count);
        Assert.Equal(new DateOnly(2026, 12, 7), result.Days[0].Date);
        Assert.Equal(new DateOnly(2026, 12, 13), result.Days[6].Date);
        var workouts = result.Days.SelectMany(day => day.Workouts).ToList();
        Assert.Equal(4, workouts.Count);
        Assert.Contains(workouts, workout =>
            workout.PlanName == "Strength" &&
            workout.ScheduledDate == new DateOnly(2026, 12, 7) &&
            workout.WorkoutName == "Lower Body" &&
            workout.Status == "Completed");
        Assert.Contains(workouts, workout =>
            workout.PlanName == "Conditioning" && workout.Status == "Missed");
        Assert.Contains(workouts, workout =>
            workout.PlanName == "Short plan" &&
            workout.ScheduledDate == new DateOnly(2026, 12, 8));
        Assert.DoesNotContain(workouts, workout => workout.PlanName == "Paused");
    }

    [Fact]
    public async Task WeekSchedule__GivenThirtyOneInclusiveDays__ReturnsAllDays()
    {
        var studentId = Guid.NewGuid();
        var fixture = CreateFixture(studentId, [], [], []);

        var result = await fixture.Handler.ExecuteAsync(
            new GetStudentWeekScheduleQuery(
                studentId,
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 1, 31)),
            CancellationToken.None);

        Assert.Equal(31, result.Days.Count);
        Assert.Equal(new DateOnly(2026, 1, 31), result.Days[^1].Date);
    }

    [Fact]
    public async Task WeekSchedule__GivenThirtyTwoDays__RejectsRangeBeforeRepositoryAccess()
    {
        var studentId = Guid.NewGuid();
        var fixture = CreateFixture(studentId, [], [], []);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                new GetStudentWeekScheduleQuery(
                    studentId,
                    new DateOnly(2026, 1, 1),
                    new DateOnly(2026, 2, 1)),
                CancellationToken.None));

        Assert.Contains("31 days", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.EnrollmentRepository.DidNotReceive()
            .GetByStudentIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    private static Fixture CreateFixture(
        Guid studentId,
        List<PlanEnrollment> enrollments,
        List<WorkoutPlan> plans,
        List<WorkoutLogEntry> logs)
    {
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>())
            .Returns(enrollments);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        foreach (var plan in plans)
            planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>()).Returns(logs);

        return new Fixture(
            new GetStudentWeekScheduleQueryHandler(
                enrollmentRepository,
                planRepository,
                logRepository),
            enrollmentRepository);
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

    private sealed record Fixture(
        GetStudentWeekScheduleQueryHandler Handler,
        IPlanEnrollmentRepository EnrollmentRepository);
}
