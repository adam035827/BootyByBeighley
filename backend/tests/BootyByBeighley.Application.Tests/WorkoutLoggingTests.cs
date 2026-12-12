using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.WorkoutLogging.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class WorkoutLoggingTests
{
    [Fact]
    public async Task CompleteWorkout__GivenEnrollmentOwnedByAnotherStudent__ShouldReject()
    {
        var studentId = Guid.NewGuid();
        var enrollmentOwnerId = Guid.NewGuid();
        var context = CreatePublishedWorkoutContext(enrollmentOwnerId, 1);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        enrollmentRepository.GetByIdAsync(context.Enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(context.Enrollment);
        planRepository.GetByIdWithWorkoutsAsync(context.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(context.Plan);
        var handler = new LogWorkoutCompletionCommandHandler(
            logRepository,
            enrollmentRepository,
            planRepository);

        var command = CreateCompletionCommand(studentId, context, context.WorkoutMovements[0].Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(command, CancellationToken.None));
        await logRepository.DidNotReceive().SaveCompletionAsync(
            Arg.Any<WorkoutLogEntry>(),
            Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteWorkout__GivenWorkoutMovement__ShouldTrackPrByMovementId()
    {
        var studentId = Guid.NewGuid();
        var context = CreatePublishedWorkoutContext(studentId, 1);
        var logRepository = CreateCompletingLogRepository();
        var handler = CreateCompletionHandler(context, logRepository);
        var movement = context.WorkoutMovements[0];
        IReadOnlyDictionary<Guid, decimal>? capturedWeights = null;
        logRepository.When(repository => repository.SaveCompletionAsync(
                Arg.Any<WorkoutLogEntry>(),
                Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
                Arg.Any<CancellationToken>()))
            .Do(call => capturedWeights = call.ArgAt<IReadOnlyDictionary<Guid, decimal>>(1));

        await handler.ExecuteAsync(
            CreateCompletionCommand(studentId, context, movement.Id, weight: 42.5m),
            CancellationToken.None);

        Assert.NotNull(capturedWeights);
        Assert.Equal(42.5m, capturedWeights[movement.MovementId]);
        Assert.DoesNotContain(movement.Id, capturedWeights.Keys);
    }

    [Fact]
    public async Task CompleteWorkout__GivenSetOneForMultipleMovements__ShouldAcceptBoth()
    {
        var studentId = Guid.NewGuid();
        var context = CreatePublishedWorkoutContext(studentId, 2);
        var logRepository = CreateCompletingLogRepository();
        var handler = CreateCompletionHandler(context, logRepository);
        var command = CreateCompletionCommand(
            studentId,
            context,
            context.WorkoutMovements[0].Id,
            additionalSets:
            [
                new LoggedSetInput(
                    context.WorkoutMovements[1].Id,
                    1,
                    8,
                    10m,
                    null)
            ]);

        var result = await handler.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        await logRepository.Received(1).SaveCompletionAsync(
            Arg.Is<WorkoutLogEntry>(entry => entry.LoggedSets.Count == 2),
            Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkMissed__GivenExistingOperation__ShouldReturnExistingWithoutSaving()
    {
        var studentId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var scheduledDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var existing = WorkoutLogEntry.CreateMissed(
            studentId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            operationId,
            scheduledDate,
            "Already recorded");
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByOperationIdAsync(studentId, operationId, Arg.Any<CancellationToken>())
            .Returns(existing);
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var handler = new MarkWorkoutMissedCommandHandler(
            logRepository,
            enrollmentRepository,
            planRepository);

        var result = await handler.ExecuteAsync(
            new MarkWorkoutMissedCommand(
                studentId,
                existing.PlanEnrollmentId,
                existing.WorkoutId,
                "Retry",
                null,
                operationId,
                scheduledDate),
            CancellationToken.None);

        Assert.Equal(existing.Id, result.Id);
        Assert.Equal("Missed", result.Status);
        await logRepository.DidNotReceive().SaveCompletionAsync(
            Arg.Any<WorkoutLogEntry>(),
            Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
            Arg.Any<CancellationToken>());
        await enrollmentRepository.DidNotReceive().GetByIdAsync(
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkMissed__GivenConcurrentSaveWinner__ShouldReturnWinnerFromAtomicSave()
    {
        var studentId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var context = CreatePublishedWorkoutContext(studentId, 1);
        var scheduledDate = context.Enrollment.GetNextTrainingDate(
            DateOnly.FromDateTime(DateTime.UtcNow))!.Value;
        var existing = WorkoutLogEntry.CreateMissed(
            studentId,
            context.Workout.Id,
            context.Enrollment.Id,
            operationId,
            scheduledDate);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.SaveCompletionAsync(
                Arg.Any<WorkoutLogEntry>(),
                Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
                Arg.Any<CancellationToken>())
            .Returns(new WorkoutCompletionSaveResult(existing, false, []));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByIdAsync(context.Enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(context.Enrollment);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(context.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(context.Plan);
        var handler = new MarkWorkoutMissedCommandHandler(
            logRepository,
            enrollmentRepository,
            planRepository);

        var result = await handler.ExecuteAsync(
            new MarkWorkoutMissedCommand(
                studentId,
                context.Enrollment.Id,
                context.Workout.Id,
                "Injury",
                "Retry",
                operationId,
                scheduledDate),
            CancellationToken.None);

        Assert.Equal(existing.Id, result.Id);
        await logRepository.Received(1).SaveCompletionAsync(
            Arg.Is<WorkoutLogEntry>(entry =>
                entry.OperationId == operationId &&
                entry.Status == WorkoutStatus.Missed),
            Arg.Is<IReadOnlyDictionary<Guid, decimal>>(weights => weights.Count == 0),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void MarkMissedCommand__GivenEmptyOperationId__ShouldFailValidation()
    {
        var command = new MarkWorkoutMissedCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            null,
            null,
            Guid.Empty,
            DateOnly.FromDateTime(DateTime.UtcNow));

        var errors = Validator.TryValidateObject(
            command,
            new ValidationContext(command),
            [],
            validateAllProperties: true);

        Assert.False(errors);
        Assert.Throws<ArgumentException>(() => WorkoutLogEntry.CreateMissed(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.Empty,
            DateOnly.FromDateTime(DateTime.UtcNow)));
    }

    [Fact]
    public async Task SubmitFeedback__GivenAnotherStudentsLog__ShouldRejectAndNotPersist()
    {
        var ownerId = Guid.NewGuid();
        var log = CreateCompletedLog(ownerId);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
        var handler = new SubmitWorkoutFeedbackCommandHandler(logRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new SubmitWorkoutFeedbackCommand(Guid.NewGuid(), log.Id, 4, "Good"),
                CancellationToken.None));
        await logRepository.DidNotReceive().SaveFeedbackAsync(
            Arg.Any<WorkoutFeedback>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitFeedback__GivenMissedLog__ShouldReject()
    {
        var ownerId = Guid.NewGuid();
        var log = WorkoutLogEntry.CreateMissed(
            ownerId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow));
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
        var handler = new SubmitWorkoutFeedbackCommandHandler(logRepository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new SubmitWorkoutFeedbackCommand(ownerId, log.Id, 3, null),
                CancellationToken.None));
        await logRepository.DidNotReceive().SaveFeedbackAsync(
            Arg.Any<WorkoutFeedback>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitFeedback__GivenOwnCompletedLog__ShouldPersistFeedback()
    {
        var ownerId = Guid.NewGuid();
        var log = CreateCompletedLog(ownerId);
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
        logRepository.SaveFeedbackAsync(
                Arg.Any<WorkoutFeedback>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<WorkoutFeedback>());
        var handler = new SubmitWorkoutFeedbackCommandHandler(logRepository);

        var result = await handler.ExecuteAsync(
            new SubmitWorkoutFeedbackCommand(ownerId, log.Id, 5, "Strong session"),
            CancellationToken.None);

        Assert.Equal(5, result.DifficultyRating);
        await logRepository.Received(1).SaveFeedbackAsync(
            Arg.Is<WorkoutFeedback>(feedback =>
                feedback.UserId == ownerId &&
                feedback.WorkoutLogEntryId == log.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SubmitFeedback__GivenConcurrentRetryWinner__ShouldReturnExistingFeedback()
    {
        var ownerId = Guid.NewGuid();
        var log = CreateCompletedLog(ownerId);
        var existing = WorkoutFeedback.Create(log.Id, ownerId, 3, "Original");
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        logRepository.GetByIdAsync(log.Id, Arg.Any<CancellationToken>()).Returns(log);
        logRepository.SaveFeedbackAsync(
                Arg.Any<WorkoutFeedback>(),
                Arg.Any<CancellationToken>())
            .Returns(existing);
        var handler = new SubmitWorkoutFeedbackCommandHandler(logRepository);

        var result = await handler.ExecuteAsync(
            new SubmitWorkoutFeedbackCommand(ownerId, log.Id, 5, "Retry"),
            CancellationToken.None);

        Assert.Equal(existing.Id, result.Id);
        Assert.Equal(existing.DifficultyRating, result.DifficultyRating);
    }

    [Fact]
    public void CompletionCommand__GivenNonUtcOrFutureCompletedAt__ShouldFailValidation()
    {
        var studentId = Guid.NewGuid();
        var context = CreatePublishedWorkoutContext(studentId, 1);
        var futureCommand = CreateCompletionCommand(
            studentId,
            context,
            context.WorkoutMovements[0].Id,
            completedAt: DateTime.UtcNow.AddMinutes(5));
        var localCommand = futureCommand with
        {
            CompletedAt = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Local)
        };

        var futureErrors = Validator.TryValidateObject(
            futureCommand,
            new ValidationContext(futureCommand),
            [],
            validateAllProperties: true);
        var localErrors = Validator.TryValidateObject(
            localCommand,
            new ValidationContext(localCommand),
            [],
            validateAllProperties: true);

        Assert.False(futureErrors);
        Assert.False(localErrors);
        Assert.Throws<ArgumentException>(() => WorkoutLogEntry.CreateCompleted(
            studentId,
            context.Workout.Id,
            context.Enrollment.Id,
            [WorkoutLogSetEntry.Create(Guid.Empty, context.WorkoutMovements[0].Id, 1, 8)],
            scheduledDate: DateOnly.FromDateTime(DateTime.UtcNow),
            completedAt: DateTime.UtcNow.AddMinutes(1)));
    }

    private static LogWorkoutCompletionCommandHandler CreateCompletionHandler(
        PublishedWorkoutContext context,
        IWorkoutLogRepository logRepository)
    {
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        enrollmentRepository.GetByIdAsync(context.Enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(context.Enrollment);
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        planRepository.GetByIdWithWorkoutsAsync(context.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(context.Plan);
        return new LogWorkoutCompletionCommandHandler(
            logRepository,
            enrollmentRepository,
            planRepository);
    }

    private static IWorkoutLogRepository CreateCompletingLogRepository()
    {
        var repository = Substitute.For<IWorkoutLogRepository>();
        repository.SaveCompletionAsync(
                Arg.Any<WorkoutLogEntry>(),
                Arg.Any<IReadOnlyDictionary<Guid, decimal>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => new WorkoutCompletionSaveResult(
                call.ArgAt<WorkoutLogEntry>(0),
                true,
                []));
        return repository;
    }

    private static LogWorkoutCompletionCommand CreateCompletionCommand(
        Guid studentId,
        PublishedWorkoutContext context,
        Guid workoutMovementId,
        decimal? weight = 20m,
        List<LoggedSetInput>? additionalSets = null,
        DateTime? completedAt = null)
    {
        var sets = new List<LoggedSetInput>
        {
            new(workoutMovementId, 1, 8, weight, null)
        };
        if (additionalSets is not null)
            sets.AddRange(additionalSets);

        return new LogWorkoutCompletionCommand(
            studentId,
            context.Workout.Id,
            context.Enrollment.Id,
            sets,
            null,
            completedAt,
            Guid.NewGuid(),
            context.Enrollment.GetNextTrainingDate(DateOnly.FromDateTime(DateTime.UtcNow))!.Value);
    }

    private static WorkoutLogEntry CreateCompletedLog(Guid studentId)
    {
        return WorkoutLogEntry.CreateCompleted(
            studentId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            [WorkoutLogSetEntry.Create(Guid.Empty, Guid.NewGuid(), 1, 8)],
            DateOnly.FromDateTime(DateTime.UtcNow));
    }

    private static PublishedWorkoutContext CreatePublishedWorkoutContext(
        Guid studentId,
        int movementCount)
    {
        var plan = WorkoutPlan.Create("Plan", Difficulty.Beginner, 4, 3);
        var workout = plan.AddWorkout("Workout", 45, "Session");
        for (var index = 0; index < movementCount; index++)
            workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        var today = (int)DateTime.UtcNow.DayOfWeek;
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [(DayOfWeek)today, (DayOfWeek)((today + 2) % 7), (DayOfWeek)((today + 4) % 7)],
            4);
        return new PublishedWorkoutContext(plan, workout, enrollment, workout.Movements.ToList());
    }

    private sealed record PublishedWorkoutContext(
        WorkoutPlan Plan,
        Workout Workout,
        PlanEnrollment Enrollment,
        List<WorkoutMovement> WorkoutMovements);
}
