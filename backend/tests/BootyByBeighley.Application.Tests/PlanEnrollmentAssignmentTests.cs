using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Users;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class PlanEnrollmentAssignmentTests
{
    [Fact]
    public async Task Enroll__GivenActiveSamePlanAssignment__ShouldReviseInPlace()
    {
        var fixture = CreateFixture();
        var oldStart = ToUtcDate(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));
        var newStart = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3);
        var enrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            oldStart);
        fixture.EnrollmentRepository
            .GetActiveByStudentAndPlanAsync(
                fixture.Student.Id,
                fixture.Plan.Id,
                Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var result = await fixture.Handler.ExecuteAsync(
            new EnrollStudentToPlanCommand(
                fixture.Student.Id,
                fixture.Plan.Id,
                [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
                newStart),
            CancellationToken.None);

        Assert.Equal(enrollment.Id, result.Id);
        Assert.Equal(ToUtcDate(newStart), enrollment.StartDate);
        Assert.Equal(ToUtcDate(newStart).AddDays(fixture.Plan.DurationWeeks * 7), enrollment.PlannedEndDate);
        Assert.Equal(
            [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
            enrollment.GetSelectedTrainingDays());
        await fixture.EnrollmentRepository.Received(1)
            .UpdateAsync(enrollment, Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .AddAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenLogsForChangedSchedule__ArchivesOldAndCreatesReplacement()
    {
        var fixture = CreateFixture();
        var oldEnrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            ToUtcDate(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-7)));
        fixture.EnrollmentRepository
            .GetActiveByStudentAndPlanAsync(fixture.Student.Id, fixture.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(oldEnrollment);
        fixture.WorkoutLogRepository
            .HasLogsForEnrollmentAsync(oldEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(true);
        var newStart = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);

        var result = await fixture.Handler.ExecuteAsync(
            new EnrollStudentToPlanCommand(
                fixture.Student.Id,
                fixture.Plan.Id,
                [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
                newStart),
            CancellationToken.None);

        Assert.NotEqual(oldEnrollment.Id, result.Id);
        Assert.Equal(PlanEnrollmentStatus.Archived, oldEnrollment.Status);
        Assert.Equal("Active", result.Status);
        await fixture.EnrollmentRepository.Received(1).ReplaceActiveAssignmentAsync(
            oldEnrollment,
            Arg.Is<PlanEnrollment>(replacement =>
                replacement.Id == result.Id &&
                replacement.Status == PlanEnrollmentStatus.Active &&
                replacement.StartDate == ToUtcDate(newStart)),
            Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .AddAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenExactActiveSchedule__ReturnsExistingWithoutMutation()
    {
        var fixture = CreateFixture();
        var start = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1);
        var enrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            ToUtcDate(start));
        fixture.EnrollmentRepository
            .GetActiveByStudentAndPlanAsync(fixture.Student.Id, fixture.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(enrollment);

        var result = await fixture.Handler.ExecuteAsync(
            new EnrollStudentToPlanCommand(
                fixture.Student.Id,
                fixture.Plan.Id,
                [DayOfWeek.Friday, DayOfWeek.Monday, DayOfWeek.Wednesday],
                start),
            CancellationToken.None);

        Assert.Equal(enrollment.Id, result.Id);
        await fixture.WorkoutLogRepository.DidNotReceive()
            .HasLogsForEnrollmentAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .ReplaceActiveAssignmentAsync(
                Arg.Any<PlanEnrollment>(),
                Arg.Any<PlanEnrollment>(),
                Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenNoLogsAndPreservedPastStart__RevisesInPlace()
    {
        var fixture = CreateFixture();
        var pastStart = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-10);
        var enrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            ToUtcDate(pastStart));
        fixture.EnrollmentRepository
            .GetActiveByStudentAndPlanAsync(fixture.Student.Id, fixture.Plan.Id, Arg.Any<CancellationToken>())
            .Returns(enrollment);
        fixture.WorkoutLogRepository
            .HasLogsForEnrollmentAsync(enrollment.Id, Arg.Any<CancellationToken>())
            .Returns(false);

        var result = await fixture.Handler.ExecuteAsync(
            new EnrollStudentToPlanCommand(
                fixture.Student.Id,
                fixture.Plan.Id,
                [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
                pastStart),
            CancellationToken.None);

        Assert.Equal(enrollment.Id, result.Id);
        Assert.Equal(ToUtcDate(pastStart), enrollment.StartDate);
        Assert.Equal(
            [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday],
            enrollment.GetSelectedTrainingDays());
        await fixture.EnrollmentRepository.Received(1)
            .UpdateAsync(enrollment, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenNewPastStart__RejectsRequest()
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                new EnrollStudentToPlanCommand(
                    fixture.Student.Id,
                    fixture.Plan.Id,
                    [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
                    DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1)),
                CancellationToken.None));

        Assert.Contains("today or later", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.EnrollmentRepository.DidNotReceive()
            .AddAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenDuplicateTrainingDays__ShouldRejectRequest()
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                ValidCommand(
                    fixture,
                    [DayOfWeek.Monday, DayOfWeek.Monday, DayOfWeek.Friday]),
                CancellationToken.None));

        Assert.Contains("distinct", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.UserRepository.DidNotReceive()
            .GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenWrongTrainingDayCount__ShouldRejectRequest()
    {
        var fixture = CreateFixture();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(
                ValidCommand(fixture, [DayOfWeek.Monday, DayOfWeek.Wednesday]),
                CancellationToken.None));

        Assert.Contains("exactly 3", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.EnrollmentRepository.DidNotReceive()
            .AddAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Enroll__GivenUnpublishedPlan__ShouldRejectConflict()
    {
        var fixture = CreateFixture(published: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None));

        Assert.Contains("not published", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Enroll__GivenMissingPlan__ShouldRejectNotFound()
    {
        var fixture = CreateFixture();
        fixture.PlanRepository
            .GetByIdAsync(fixture.Plan.Id, Arg.Any<CancellationToken>())
            .Returns((WorkoutPlan?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None));
    }

    [Fact]
    public async Task Enroll__GivenMissingStudent__ShouldRejectNotFound()
    {
        var fixture = CreateFixture();
        fixture.UserRepository
            .GetByIdAsync(fixture.Student.Id, Arg.Any<CancellationToken>())
            .Returns((User?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None));
    }

    [Fact]
    public async Task Enroll__GivenCoachInsteadOfStudent__ShouldRejectRequest()
    {
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var workoutLogRepository = Substitute.For<IWorkoutLogRepository>();
        var coach = User.CreateCoach("coach@example.com", "hash", "Casey", "Coach");
        var plan = CreatePublishedPlan();
        userRepository.GetByIdAsync(coach.Id, Arg.Any<CancellationToken>()).Returns(coach);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var handler = new EnrollStudentToPlanCommandHandler(
            enrollmentRepository,
            planRepository,
            userRepository,
            workoutLogRepository);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new EnrollStudentToPlanCommand(
                    coach.Id,
                    plan.Id,
                    [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
                    DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1)),
                CancellationToken.None));

        Assert.Contains("not a student", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Enroll__GivenArchivedSamePlanAssignment__ShouldCreateNewEnrollment()
    {
        var fixture = CreateFixture();
        var archived = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            ToUtcDate(DateOnly.FromDateTime(DateTime.UtcNow)));
        archived.Archive();
        fixture.EnrollmentRepository
            .GetActiveByStudentAndPlanAsync(
                fixture.Student.Id,
                fixture.Plan.Id,
                Arg.Any<CancellationToken>())
            .Returns((PlanEnrollment?)null);

        var result = await fixture.Handler.ExecuteAsync(
            ValidCommand(fixture),
            CancellationToken.None);

        Assert.NotEqual(archived.Id, result.Id);
        Assert.Equal(PlanEnrollmentStatus.Archived, archived.Status);
        await fixture.EnrollmentRepository.Received(1)
            .AddAsync(
                Arg.Is<PlanEnrollment>(enrollment => enrollment.Id == result.Id),
                Arg.Any<CancellationToken>());
        await fixture.EnrollmentRepository.DidNotReceive()
            .UpdateAsync(Arg.Any<PlanEnrollment>(), Arg.Any<CancellationToken>());
    }

    private static Fixture CreateFixture(bool published = true)
    {
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var workoutLogRepository = Substitute.For<IWorkoutLogRepository>();
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var plan = published ? CreatePublishedPlan() : WorkoutPlan.Create(
            "Draft plan",
            Difficulty.Beginner,
            6,
            3);
        userRepository.GetByIdAsync(student.Id, Arg.Any<CancellationToken>()).Returns(student);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var handler = new EnrollStudentToPlanCommandHandler(
            enrollmentRepository,
            planRepository,
            userRepository,
            workoutLogRepository);

        return new Fixture(
            handler,
            enrollmentRepository,
            planRepository,
            userRepository,
            workoutLogRepository,
            student,
            plan);
    }

    private static EnrollStudentToPlanCommand ValidCommand(
        Fixture fixture,
        List<DayOfWeek>? days = null)
    {
        return new EnrollStudentToPlanCommand(
            fixture.Student.Id,
            fixture.Plan.Id,
            days ?? [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1));
    }

    private static WorkoutPlan CreatePublishedPlan()
    {
        var plan = WorkoutPlan.Create("Strength", Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }

    private static DateTime ToUtcDate(DateOnly date)
    {
        return date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
    }

    private sealed record Fixture(
        EnrollStudentToPlanCommandHandler Handler,
        IPlanEnrollmentRepository EnrollmentRepository,
        IWorkoutPlanRepository PlanRepository,
        IUserRepository UserRepository,
        IWorkoutLogRepository WorkoutLogRepository,
        User Student,
        WorkoutPlan Plan);
}
