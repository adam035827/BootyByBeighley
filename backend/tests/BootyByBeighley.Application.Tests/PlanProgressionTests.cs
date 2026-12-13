using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Application.Features.PlanEnrollment.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class PlanProgressionTests
{
    [Fact]
    public async Task Status__EnrollmentWithinTwoWeeks__OffersPublishedNextPhase()
    {
        var today = new DateOnly(2026, 12, 15);
        var current = CreatePublishedPlan("Foundation", 3, 4);
        var next = CreatePublishedPlan("Build", 3, 6);
        current.SetNextPhase(next.Id);
        var enrollment = CreateEnrollment(Guid.NewGuid(), current, today.AddDays(-21));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        enrollmentRepository.GetByStudentIdAsync(enrollment.UserId, Arg.Any<CancellationToken>())
            .Returns([enrollment]);
        planRepository.GetByIdAsync(current.Id, Arg.Any<CancellationToken>()).Returns(current);
        planRepository.GetByIdAsync(next.Id, Arg.Any<CancellationToken>()).Returns(next);
        var handler = new GetPlanProgressionQueryHandler(enrollmentRepository, planRepository);

        var result = await handler.ExecuteAsync(
            new GetPlanProgressionQuery(enrollment.UserId, today),
            CancellationToken.None);

        var progression = Assert.Single(result);
        Assert.Equal("Advance", progression.Action);
        Assert.Equal(next.Id, progression.NextPlanId);
        Assert.Equal(today.AddDays(-21).AddDays(4 * 7 + 1), progression.NextStartDate);
    }

    [Fact]
    public async Task Progress__AdvanceToNextPhase__CompletesSourceAndCreatesLinkedEnrollment()
    {
        var studentId = Guid.NewGuid();
        var current = CreatePublishedPlan("Foundation", 3, 1);
        var next = CreatePublishedPlan("Build", 3, 6);
        current.SetNextPhase(next.Id);
        var enrollment = CreateEnrollment(studentId, current, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2));
        var fixture = CreateCommandFixture(studentId, current, next, enrollment);

        var result = await fixture.Handler.ExecuteAsync(
            new ProgressPlanEnrollmentCommand(
                studentId,
                enrollment.Id,
                Guid.NewGuid(),
                PlanProgressionChoice.AdvanceNextPhase,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]),
            CancellationToken.None);

        Assert.Equal(next.Id, result.PlanId);
        Assert.Equal(PlanEnrollmentStatus.Active, enrollment.Status);
        await fixture.Repository.Received(1).ReplaceActiveAssignmentAsync(
            enrollment,
            Arg.Is<PlanEnrollment>(replacement =>
                replacement.WorkoutPlanId == next.Id &&
                replacement.ProgressedFromEnrollmentId == enrollment.Id &&
                replacement.ProgressionChoice == PlanProgressionChoice.AdvanceNextPhase),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Progress__ExpiredCurrentPlan__RenewsAfterExpiry()
    {
        var studentId = Guid.NewGuid();
        var current = CreatePublishedPlan("Foundation", 3, 1);
        var enrollment = CreateEnrollment(studentId, current, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-8));
        var fixture = CreateCommandFixture(studentId, current, null, enrollment);

        var result = await fixture.Handler.ExecuteAsync(
            new ProgressPlanEnrollmentCommand(
                studentId,
                enrollment.Id,
                Guid.NewGuid(),
                PlanProgressionChoice.RenewCurrent,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]),
            CancellationToken.None);

        Assert.Equal(current.Id, result.PlanId);
        Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), DateOnly.FromDateTime(result.StartDate));
        Assert.Equal(PlanEnrollmentStatus.Completed, enrollment.Status);
    }

    [Fact]
    public async Task Progress__CurrentPlanNotEnded__RejectsSamePlanRenewal()
    {
        var studentId = Guid.NewGuid();
        var current = CreatePublishedPlan("Foundation", 3, 2);
        var enrollment = CreateEnrollment(studentId, current, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7));
        var fixture = CreateCommandFixture(studentId, current, null, enrollment);

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Handler.ExecuteAsync(
            new ProgressPlanEnrollmentCommand(
                studentId,
                enrollment.Id,
                Guid.NewGuid(),
                PlanProgressionChoice.RenewCurrent,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]),
            CancellationToken.None));

        await fixture.Repository.DidNotReceive().ReplaceActiveAssignmentAsync(
            Arg.Any<PlanEnrollment>(), Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Progress__DifferentPayloadForExistingOperation__RejectsReplay()
    {
        var studentId = Guid.NewGuid();
        var current = CreatePublishedPlan("Foundation", 3, 1);
        var source = CreateEnrollment(studentId, current, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-8));
        var replacement = CreateEnrollment(studentId, current, DateOnly.FromDateTime(DateTime.UtcNow));
        var operationId = Guid.NewGuid();
        replacement.MarkProgression(source.Id, operationId, PlanProgressionChoice.RenewCurrent);
        var fixture = CreateCommandFixture(studentId, current, null, source);
        fixture.Repository.GetByProgressionOperationAsync(studentId, operationId, Arg.Any<CancellationToken>())
            .Returns(replacement);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => fixture.Handler.ExecuteAsync(
            new ProgressPlanEnrollmentCommand(
                studentId,
                source.Id,
                operationId,
                PlanProgressionChoice.AdvanceNextPhase,
                [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]),
            CancellationToken.None));

        Assert.Contains("different plan progression", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static (IPlanEnrollmentRepository Repository, ProgressPlanEnrollmentCommandHandler Handler)
        CreateCommandFixture(Guid studentId, WorkoutPlan current, WorkoutPlan? next, PlanEnrollment enrollment)
    {
        var repository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        repository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>()).Returns(enrollment);
        repository.GetActiveByStudentAndPlanAsync(studentId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((PlanEnrollment?)null);
        planRepository.GetByIdAsync(current.Id, Arg.Any<CancellationToken>()).Returns(current);
        if (next is not null)
            planRepository.GetByIdAsync(next.Id, Arg.Any<CancellationToken>()).Returns(next);
        return (repository, new ProgressPlanEnrollmentCommandHandler(repository, planRepository));
    }

    private static PlanEnrollment CreateEnrollment(Guid studentId, WorkoutPlan plan, DateOnly start) =>
        PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            plan.DurationWeeks,
            start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

    private static WorkoutPlan CreatePublishedPlan(string name, int frequency, int durationWeeks)
    {
        var plan = WorkoutPlan.Create(name, Difficulty.Intermediate, durationWeeks, frequency);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }
}
