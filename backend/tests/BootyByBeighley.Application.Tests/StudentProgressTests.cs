using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutLogging.Queries;
using BootyByBeighley.Domain.PersonalRecords;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Movements;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Domain.WorkoutPlans;
using BootyByBeighley.Domain;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class StudentProgressTests
{
    [Fact]
    public async Task Progress__GivenCompletedWeightedSets__ReturnsCurrentRecordAndChronologicalHistory()
    {
        var studentId = Guid.NewGuid();
        var movement = Movement.Create("Back Squat", 3, 8);
        var plan = WorkoutPlan.Create("Strength", Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Lower", 45);
        workout.AddMovement(movement.Id, 3, 8, 90);
        var prescription = Assert.Single(workout.Movements);
        plan.Publish();
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            plan.DurationWeeks,
            new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));
        var firstLog = WorkoutLogEntry.CreateCompleted(
            studentId,
            workout.Id,
            enrollment.Id,
            [WorkoutLogSetEntry.Create(Guid.Empty, prescription.Id, 1, 8, 80m)],
            new DateOnly(2026, 12, 2),
            null,
            new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc));
        var secondLog = WorkoutLogEntry.CreateCompleted(
            studentId,
            workout.Id,
            enrollment.Id,
            [
                WorkoutLogSetEntry.Create(Guid.Empty, prescription.Id, 1, 6, 85m),
                WorkoutLogSetEntry.Create(Guid.Empty, prescription.Id, 2, 5, 87.5m),
            ],
            new DateOnly(2026, 12, 9),
            null,
            new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc));
        var record = PersonalRecord.Reconstitute(
            Guid.NewGuid(), studentId, movement.Id, 87.5m,
            new DateTime(2026, 12, 9, 12, 0, 0, DateTimeKind.Utc), null);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        var recordRepository = Substitute.For<IPersonalRecordRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var movementRepository = Substitute.For<IMovementRepository>();
        logRepository.CountCompletedByStudentAsync(studentId, Arg.Any<CancellationToken>()).Returns(2);
        logRepository.CountMissedByStudentAsync(studentId, Arg.Any<CancellationToken>()).Returns(1);
        logRepository.GetByStudentIdAsync(studentId, Arg.Any<CancellationToken>()).Returns([firstLog, secondLog]);
        recordRepository.GetByStudentAsync(studentId, Arg.Any<CancellationToken>()).Returns([record]);
        enrollmentRepository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        planRepository.GetByIdWithWorkoutsAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        movementRepository.GetByIdAsync(movement.Id, Arg.Any<CancellationToken>()).Returns(movement);
        var handler = new GetStudentProgressQueryHandler(
            logRepository, recordRepository, enrollmentRepository, planRepository, movementRepository);

        var result = await handler.ExecuteAsync(
            new GetStudentProgressQuery(studentId), CancellationToken.None);

        Assert.Equal(2, result.WorkoutsCompleted);
        Assert.Equal(1, result.WorkoutsMissed);
        var movementProgress = Assert.Single(result.Movements);
        Assert.Equal("Back Squat", movementProgress.MovementName);
        Assert.Equal(87.5m, movementProgress.MaxWeightKg);
        Assert.Equal(
            [80m, 87.5m],
            movementProgress.History.Select(entry => entry.MaxWeightKg).ToList());
        Assert.Equal(6, movementProgress.History[1].BestReps);
    }

    [Fact]
    public async Task Progress__GivenNoPersonalRecords__ReturnsSummaryWithEmptyMovements()
    {
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        var recordRepository = Substitute.For<IPersonalRecordRepository>();
        var handler = new GetStudentProgressQueryHandler(
            logRepository,
            recordRepository,
            Substitute.For<IPlanEnrollmentRepository>(),
            Substitute.For<IWorkoutPlanRepository>(),
            Substitute.For<IMovementRepository>());
        recordRepository.GetByStudentAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);
        logRepository.GetByStudentIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await handler.ExecuteAsync(
            new GetStudentProgressQuery(Guid.NewGuid()), CancellationToken.None);

        Assert.Empty(result.Movements);
        Assert.Equal(0, result.PersonalRecords);
    }
}
