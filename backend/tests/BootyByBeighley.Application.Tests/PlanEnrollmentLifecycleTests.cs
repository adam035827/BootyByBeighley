using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class PlanEnrollmentLifecycleTests
{
    [Fact]
    public async Task Lifecycle__PauseThenResume__PersistsBothNonTerminalStates()
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var enrollment = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1));
        repository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        var pauseHandler = new PausePlanEnrollmentCommandHandler(repository);
        var resumeHandler = new ResumePlanEnrollmentCommandHandler(repository);

        var paused = await pauseHandler.ExecuteAsync(
            new PausePlanEnrollmentCommand(enrollment.Id), CancellationToken.None);
        var resumed = await resumeHandler.ExecuteAsync(
            new ResumePlanEnrollmentCommand(enrollment.Id), CancellationToken.None);

        Assert.Equal("Paused", paused.Status);
        Assert.Equal("Active", resumed.Status);
        Assert.Equal(PlanEnrollmentStatus.Active, enrollment.Status);
        await repository.Received(2).UpdateAsync(enrollment, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lifecycle__ResumeExpiredEnrollment__RejectsWithoutSaving()
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var enrollment = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-14));
        enrollment.Pause();
        repository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        var handler = new ResumePlanEnrollmentCommandHandler(repository);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(new ResumePlanEnrollmentCommand(enrollment.Id), CancellationToken.None));

        Assert.Contains("expired", exception.Message, StringComparison.OrdinalIgnoreCase);
        await repository.DidNotReceive().UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Lifecycle__CompletePausedEnrollment__SetsUtcCompletionTimestamp()
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var enrollment = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow));
        enrollment.Pause();
        repository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        var handler = new CompletePlanEnrollmentCommandHandler(repository);
        var before = DateTime.UtcNow;

        var result = await handler.ExecuteAsync(
            new CompletePlanEnrollmentCommand(enrollment.Id), CancellationToken.None);

        Assert.Equal("Completed", result.Status);
        Assert.NotNull(result.CompletedAt);
        Assert.InRange(result.CompletedAt.Value, before, DateTime.UtcNow);
        Assert.Equal(DateTimeKind.Utc, result.CompletedAt.Value.Kind);
        await repository.Received(1).UpdateAsync(enrollment, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Lifecycle__GivenTerminalEnrollment__RejectsAllFurtherTransitions()
    {
        var completed = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow));
        completed.Complete();
        var archived = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow));
        archived.Archive();

        Assert.Throws<InvalidOperationException>(() => completed.Pause());
        Assert.Throws<InvalidOperationException>(() => completed.Resume());
        Assert.Throws<InvalidOperationException>(() => completed.Complete());
        Assert.Throws<InvalidOperationException>(() => completed.Archive());
        Assert.Throws<InvalidOperationException>(() => archived.Pause());
        Assert.Throws<InvalidOperationException>(() => archived.Resume());
        Assert.Throws<InvalidOperationException>(() => archived.Complete());
        Assert.Throws<InvalidOperationException>(() => archived.Archive());
    }

    [Fact]
    public async Task Lifecycle__ArchivePausedEnrollment__PersistsArchivedStatus()
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var enrollment = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow));
        enrollment.Pause();
        repository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        var handler = new ArchivePlanEnrollmentCommandHandler(repository);

        var result = await handler.ExecuteAsync(
            new ArchivePlanEnrollmentCommand(enrollment.Id), CancellationToken.None);

        Assert.Equal("Archived", result.Status);
        await repository.Received(1).UpdateAsync(enrollment, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Swap__GivenPublishedReplacementPlan__UsesAtomicArchiveAndReplacement()
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var existing = CreateEnrollment(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7));
        var replacementPlan = CreatePublishedPlan("Hypertrophy", 3);
        var startDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        repository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        planRepository.GetByIdAsync(replacementPlan.Id, Arg.Any<CancellationToken>())
            .Returns(replacementPlan);
        var handler = new SwapPlanEnrollmentCommandHandler(repository, planRepository);

        var result = await handler.ExecuteAsync(
            new SwapPlanEnrollmentCommand(
                existing.Id,
                replacementPlan.Id,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
                startDate),
            CancellationToken.None);

        Assert.Equal(PlanEnrollmentStatus.Archived, existing.Status);
        Assert.Equal("Active", result.Status);
        Assert.Equal(replacementPlan.Id, result.PlanId);
        await repository.Received(1).ReplaceActiveAssignmentAsync(
            existing,
            Arg.Is<PlanEnrollment>(replacement =>
                replacement.Id == result.Id &&
                replacement.UserId == existing.UserId &&
                replacement.WorkoutPlanId == replacementPlan.Id &&
                replacement.StartDate == ToUtcDate(startDate) &&
                replacement.Status == PlanEnrollmentStatus.Active),
            Arg.Any<CancellationToken>());
        await repository.DidNotReceive().UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
        await repository.DidNotReceive().AddAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    private static PlanEnrollment CreateEnrollment(DateOnly startDate)
    {
        return PlanEnrollment.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            1,
            ToUtcDate(startDate));
    }

    private static WorkoutPlan CreatePublishedPlan(string name, int frequency)
    {
        var plan = WorkoutPlan.Create(name, Difficulty.Intermediate, 6, frequency);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }

    private static DateTime ToUtcDate(DateOnly date)
    {
        return date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    }
}
