using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class UpdateMyTrainingDaysTests
{
    [Fact]
    public async Task Update__GivenOwnedUntouchedEnrollment__RevisesInPlace()
    {
        var fixture = CreateFixture();
        fixture.WorkoutLogRepository
            .HasLogsForEnrollmentAsync(fixture.Enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await fixture.Handler.ExecuteAsync(
            new UpdateMyTrainingDaysCommand(
                fixture.StudentId,
                fixture.Enrollment.Id,
                [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday]),
            CancellationToken.None);

        Assert.Equal(fixture.Enrollment.Id, result.Id);
        Assert.Equal(
            [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
            fixture.Enrollment.GetSelectedTrainingDays());
        await fixture.EnrollmentRepository.Received(1)
            .UpdateAsync(fixture.Enrollment, Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .ReplaceActiveAssignmentAsync(
                Arg.Any<PlanEnrollment>(), Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update__GivenLoggedEnrollment__ArchivesAndCreatesEffectiveTodayReplacement()
    {
        var fixture = CreateFixture();
        fixture.Enrollment = PlanEnrollment.Create(
            fixture.StudentId,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            DateTime.UtcNow.Date.AddDays(-7));
        fixture.EnrollmentRepository.GetByIdAsync(
            fixture.Enrollment.Id, Arg.Any<CancellationToken>()).Returns(fixture.Enrollment);
        fixture.WorkoutLogRepository
            .HasLogsForEnrollmentAsync(fixture.Enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await fixture.Handler.ExecuteAsync(
            new UpdateMyTrainingDaysCommand(
                fixture.StudentId,
                fixture.Enrollment.Id,
                [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday]),
            CancellationToken.None);

        Assert.NotEqual(fixture.Enrollment.Id, result.Id);
        Assert.Equal(PlanEnrollmentStatus.Archived, fixture.Enrollment.Status);
        Assert.Equal(DateTime.UtcNow.Date, result.StartDate.Date);
        await fixture.EnrollmentRepository.Received(1).ReplaceActiveAssignmentAsync(
            fixture.Enrollment,
            Arg.Is<PlanEnrollment>(replacement => replacement.Id == result.Id),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update__GivenDifferentStudent__RejectsBeforeLookupOrWrite()
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Handler.ExecuteAsync(
                new UpdateMyTrainingDaysCommand(
                    Guid.NewGuid(),
                    fixture.Enrollment.Id,
                    [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]),
                CancellationToken.None));

        Assert.Contains("belong", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.PlanRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(DayOfWeek.Monday, DayOfWeek.Monday, DayOfWeek.Friday)]
    public async Task Update__GivenDuplicateDays__RejectsBeforeWrite(
        DayOfWeek first, DayOfWeek second, DayOfWeek third)
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                new UpdateMyTrainingDaysCommand(
                    fixture.StudentId,
                    fixture.Enrollment.Id,
                    [first, second, third]),
                CancellationToken.None));

        Assert.Contains("distinct", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.EnrollmentRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update__GivenWrongDayCount__RejectsRequiredFrequency()
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                new UpdateMyTrainingDaysCommand(
                    fixture.StudentId,
                    fixture.Enrollment.Id,
                    [DayOfWeek.Monday, DayOfWeek.Wednesday]),
                CancellationToken.None));

        Assert.Contains("exactly 3", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.EnrollmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    private static Fixture CreateFixture()
    {
        var studentId = Guid.NewGuid();
        var plan = WorkoutPlan.Create("Strength", Difficulty.Beginner, 6, 3);
        var workout = plan.AddWorkout("Day A", 30);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        var enrollment = PlanEnrollment.Create(
            studentId,
            plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            plan.DurationWeeks,
            DateTime.UtcNow.Date.AddDays(1));
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var logRepository = Substitute.For<IWorkoutLogRepository>();
        enrollmentRepository.GetByIdAsync(enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);

        return new Fixture(
            new UpdateMyTrainingDaysCommandHandler(
                enrollmentRepository, planRepository, logRepository),
            enrollmentRepository,
            planRepository,
            logRepository,
            studentId,
            plan,
            enrollment);
    }

    private sealed class Fixture(
        UpdateMyTrainingDaysCommandHandler handler,
        IPlanEnrollmentRepository enrollmentRepository,
        IWorkoutPlanRepository planRepository,
        IWorkoutLogRepository workoutLogRepository,
        Guid studentId,
        WorkoutPlan plan,
        PlanEnrollment enrollment)
    {
        public UpdateMyTrainingDaysCommandHandler Handler { get; } = handler;
        public IPlanEnrollmentRepository EnrollmentRepository { get; } = enrollmentRepository;
        public IWorkoutPlanRepository PlanRepository { get; } = planRepository;
        public IWorkoutLogRepository WorkoutLogRepository { get; } = workoutLogRepository;
        public Guid StudentId { get; } = studentId;
        public WorkoutPlan Plan { get; } = plan;
        public PlanEnrollment Enrollment { get; set; } = enrollment;
    }
}
