using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutLogging.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.Movements;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class WorkoutHistoryTests
{
    [Fact]
    public async Task History__GivenLoggedWorkout__ReturnsPlanResultsNotesAndFeedback()
    {
        var studentId = Guid.NewGuid();
        var movement = Movement.Create("Goblet Squat", 3, 10);
        var plan = WorkoutPlan.Create("Strength Foundations", Difficulty.Beginner, 4, 3);
        var workout = plan.AddWorkout("Lower Body", 35);
        workout.AddMovement(movement.Id, 3, 10, 60);
        var prescription = Assert.Single(workout.Movements);
        plan.Publish();
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday],
            4,
            new DateTime(2026, 12, 7, 0, 0, 0, DateTimeKind.Utc));
        var scheduledDate = new DateOnly(2026, 12, 7);
        var log = WorkoutLogEntry.CreateCompleted(
            studentId,
            workout.Id,
            enrollment.Id,
            [WorkoutLogSetEntry.Create(Guid.Empty, prescription.Id, 1, 9, 32.5m, 75)],
            scheduledDate,
            "Felt strong",
            new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc));
        var feedback = WorkoutFeedback.Create(log.Id, studentId, 4, "Solid session");
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>()).Returns([log]);
        logRepository.GetFeedbackByLogEntryIdsAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Contains(log.Id)),
                Arg.Any<CancellationToken>())
            .Returns([feedback]);
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var movementRepository = Substitute.For<IMovementRepository>();
        movementRepository.GetByIdAsync(movement.Id, Arg.Any<CancellationToken>()).Returns(movement);
        var handler = new GetWorkoutHistoryQueryHandler(
            logRepository,
            enrollmentRepository,
            planRepository,
            movementRepository);

        var result = await handler.ExecuteAsync(
            new GetWorkoutHistoryQuery(studentId),
            CancellationToken.None);

        var entry = Assert.Single(result);
        Assert.Equal("Lower Body", entry.WorkoutName);
        Assert.Equal("Strength Foundations", entry.PlanName);
        Assert.Equal(scheduledDate, entry.Date);
        Assert.Equal("Felt strong", entry.Notes);
        Assert.Equal(4, entry.Feedback?.DifficultyRating);
        var set = Assert.Single(entry.Movements);
        Assert.Equal("Goblet Squat", set.MovementName);
        Assert.Equal(9, set.RepsCompleted);
        Assert.Equal(32.5m, set.WeightUsed);
        Assert.Equal(75, set.DurationSeconds);
    }
}
