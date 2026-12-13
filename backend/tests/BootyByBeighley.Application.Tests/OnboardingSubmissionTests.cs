using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.MatchingRules;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Domain.Users;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class OnboardingSubmissionTests
{
    [Fact]
    public async Task Submit__GivenMultipleRules__UsesPriorityAndRequiresFullMatch()
    {
        var fixture = CreateFixture();
        var wrongHigherPriority = MatchingRule.Create(
            0,
            JsonSerializer.Serialize(new Dictionary<string, string>
            {
                [OnboardingQuestionCatalog.FitnessLevel] = "Beginner",
                [OnboardingQuestionCatalog.PrimaryGoal] = "Lose weight"
            }),
            fixture.Plan.Id);
        var firstFullMatch = MatchingRule.Create(
            5,
            JsonSerializer.Serialize(new Dictionary<string, string>
            {
                [OnboardingQuestionCatalog.FitnessLevel] = "Beginner",
                [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength"
            }),
            fixture.Plan.Id);
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>())
            .Returns([firstFullMatch, wrongHigherPriority]);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.False(result.RequiresCoachReview);
        Assert.Equal(fixture.Plan.Id, result.MatchedPlan?.Id);
        Assert.NotNull(result.Enrollment);
    }

    [Fact]
    public async Task Submit__GivenTrainingDayCountDifferentFromAnswer__RejectsSubmission()
    {
        var fixture = CreateFixture();
        var command = ValidCommand(fixture) with
        {
            SelectedTrainingDays = [DayOfWeek.Monday, DayOfWeek.Wednesday]
        };

        var exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            fixture.Handler.ExecuteAsync(command, CancellationToken.None));

        Assert.Contains("selected frequency", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.OnboardingRepository.DidNotReceive().SaveSubmissionAsync(
            Arg.Any<OnboardingSubmission>(),
            Arg.Any<IReadOnlyList<QuestionnaireResponse>>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenNoFullMatch__SavesHistoryWithoutEnrollmentAndRequestsReview()
    {
        var fixture = CreateFixture();
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>())
            .Returns([MatchingRule.Create(
                0,
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.FitnessLevel] = "Advanced"
                }),
                fixture.Plan.Id)]);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.True(result.RequiresCoachReview);
        Assert.Null(result.MatchedPlan);
        Assert.Null(result.Enrollment);
        await fixture.OnboardingRepository.Received(1).SaveSubmissionAsync(
            Arg.Is<OnboardingSubmission>(submission =>
                submission.Status == OnboardingSubmissionStatus.CoachReview &&
                submission.Id == result.SubmissionId),
            Arg.Is<IReadOnlyList<QuestionnaireResponse>>(responses =>
                responses.Count == 5 &&
                responses.All(response =>
                    response.SubmissionId == result.SubmissionId &&
                    response.AnsweredAt == result.AnsweredAt)),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenMatchedRuleTargetsUnpublishedPlan__TreatsAsNoMatch()
    {
        var fixture = CreateFixture();
        var draftPlan = WorkoutPlan.Create("Draft", Difficulty.Intermediate, 6, 3);
        fixture.PlanRepository.GetByIdAsync(draftPlan.Id, Arg.Any<CancellationToken>()).Returns(draftPlan);
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>())
            .Returns([MatchingRule.Create(
                0,
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.FitnessLevel] = "Beginner"
                }),
                draftPlan.Id)]);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.True(result.RequiresCoachReview);
        Assert.Null(result.Enrollment);
    }

    [Fact]
    public async Task Submit__GivenRetakeWithLogsAndChangedDays__ArchivesOldEnrollmentAndCreatesReplacementAtomically()
    {
        var fixture = CreateFixture();
        var existing = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday],
            fixture.Plan.DurationWeeks,
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-21)
                .ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var priorSubmission = CreateMatchedSubmission(fixture.Student.Id, fixture.Plan.Id, existing.Id);
        fixture.OnboardingRepository.GetLatestMatchedAsync(fixture.Student.Id, Arg.Any<CancellationToken>())
            .Returns(priorSubmission);
        fixture.EnrollmentRepository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>())
            .Returns(existing);
        fixture.WorkoutLogRepository.HasLogsForEnrollmentAsync(existing.Id, Arg.Any<CancellationToken>())
            .Returns(true);
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>())
            .Returns([MatchingRule.Create(
                0,
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength"
                }),
                fixture.Plan.Id)]);
        var changedDaysCommand = ValidCommand(fixture) with
        {
            SelectedTrainingDays = [DayOfWeek.Tuesday, DayOfWeek.Thursday, DayOfWeek.Saturday]
        };

        var result = await fixture.Handler.ExecuteAsync(changedDaysCommand, CancellationToken.None);

        Assert.Equal(PlanEnrollmentStatus.Archived, existing.Status);
        Assert.NotEqual(existing.Id, result.Enrollment?.Id);
        await fixture.OnboardingRepository.Received(1).SaveSubmissionAsync(
            Arg.Any<OnboardingSubmission>(),
            Arg.Is<IReadOnlyList<QuestionnaireResponse>>(responses => responses.Count == 5),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == null),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == existing),
            Arg.Is<PlanEnrollment?>(replacement =>
                replacement != null &&
                replacement.Id == result.Enrollment!.Id &&
                replacement.Status == PlanEnrollmentStatus.Active &&
                replacement.GetSelectedTrainingDays().ToHashSet().SetEquals(changedDaysCommand.SelectedTrainingDays)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenRetakeFromPlanAtoPlanB__ArchivesOnlyPriorOnboardingEnrollment()
    {
        var fixture = CreateFixture();
        var priorEnrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            ValidCommand(fixture).SelectedTrainingDays,
            fixture.Plan.DurationWeeks,
            DateTime.UtcNow.AddDays(-7));
        var priorSubmission = CreateMatchedSubmission(fixture.Student.Id, fixture.Plan.Id, priorEnrollment.Id);
        var planB = CreatePublishedPlan("Conditioning");
        fixture.OnboardingRepository.GetLatestMatchedAsync(fixture.Student.Id, Arg.Any<CancellationToken>())
            .Returns(priorSubmission);
        fixture.EnrollmentRepository.GetByIdAsync(priorEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(priorEnrollment);
        fixture.PlanRepository.GetByIdAsync(planB.Id, Arg.Any<CancellationToken>()).Returns(planB);
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>()).Returns([
            MatchingRule.Create(
                0,
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength"
                }),
                planB.Id)
        ]);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.Equal(PlanEnrollmentStatus.Archived, priorEnrollment.Status);
        Assert.Equal(planB.Id, result.Enrollment?.PlanId);
        await fixture.OnboardingRepository.Received(1).SaveSubmissionAsync(
            Arg.Is<OnboardingSubmission>(submission => submission.MatchedPlanId == planB.Id),
            Arg.Any<IReadOnlyList<QuestionnaireResponse>>(),
            Arg.Is<PlanEnrollment?>(enrollment =>
                enrollment != null && enrollment.WorkoutPlanId == planB.Id),
            Arg.Any<PlanEnrollment?>(),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == priorEnrollment),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenNearEndRetake__CreatesRecommendationWithoutMutatingEnrollment()
    {
        var fixture = CreateFixture();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var existing = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            ValidCommand(fixture).SelectedTrainingDays,
            fixture.Plan.DurationWeeks,
            today.AddDays(-32).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var prior = CreateMatchedSubmission(fixture.Student.Id, fixture.Plan.Id, existing.Id);
        fixture.OnboardingRepository.GetLatestMatchedAsync(fixture.Student.Id, Arg.Any<CancellationToken>())
            .Returns(prior);
        fixture.EnrollmentRepository.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>())
            .Returns(existing);
        fixture.RuleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>()).Returns([
            MatchingRule.Create(
                0,
                JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength"
                }),
                fixture.Plan.Id)
        ]);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.True(result.RequiresCoachReview);
        Assert.False(result.RequiresStudentAcceptance);
        Assert.Equal(fixture.Plan.Id, result.MatchedPlan?.Id);
        Assert.Null(result.Enrollment);
        Assert.Equal(PlanEnrollmentStatus.Active, existing.Status);
        await fixture.OnboardingRepository.Received(1).SaveSubmissionAsync(
            Arg.Is<OnboardingSubmission>(submission =>
                submission.Status == OnboardingSubmissionStatus.PhaseCoachApproval &&
                submission.SourceEnrollmentId == existing.Id &&
                submission.MatchedPlanId == fixture.Plan.Id),
            Arg.Any<IReadOnlyList<QuestionnaireResponse>>(),
            null,
            null,
            null,
            null,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenRetakeWithNoMatch__ArchivesPriorOnboardingEnrollmentAndPersistsReview()
    {
        var fixture = CreateFixture();
        var priorEnrollment = PlanEnrollment.Create(
            fixture.Student.Id,
            fixture.Plan.Id,
            ValidCommand(fixture).SelectedTrainingDays,
            fixture.Plan.DurationWeeks,
            DateTime.UtcNow.AddDays(-7));
        fixture.OnboardingRepository.GetLatestMatchedAsync(fixture.Student.Id, Arg.Any<CancellationToken>())
            .Returns(CreateMatchedSubmission(fixture.Student.Id, fixture.Plan.Id, priorEnrollment.Id));
        fixture.EnrollmentRepository.GetByIdAsync(priorEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(priorEnrollment);

        var result = await fixture.Handler.ExecuteAsync(ValidCommand(fixture), CancellationToken.None);

        Assert.True(result.RequiresCoachReview);
        Assert.Equal(PlanEnrollmentStatus.Archived, priorEnrollment.Status);
        await fixture.OnboardingRepository.Received(1).SaveSubmissionAsync(
            Arg.Is<OnboardingSubmission>(submission =>
                submission.Status == OnboardingSubmissionStatus.CoachReview &&
                submission.SourceEnrollmentId == priorEnrollment.Id),
            Arg.Any<IReadOnlyList<QuestionnaireResponse>>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<PlanEnrollment?>(),
            Arg.Is<PlanEnrollment?>(enrollment => enrollment == priorEnrollment),
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit__GivenSameOperationAndPayload__ReplaysCommittedResult()
    {
        var fixture = CreateFixture();
        var command = ValidCommand(fixture);
        var existing = OnboardingSubmission.Create(
            fixture.Student.Id,
            command.OperationId,
            JsonSerializer.Serialize(command.Answers),
            JsonSerializer.Serialize(command.SelectedTrainingDays),
            DateTime.UtcNow);
        fixture.OnboardingRepository
            .GetByOperationIdAsync(fixture.Student.Id, command.OperationId, Arg.Any<CancellationToken>())
            .Returns(existing);
        fixture.OnboardingRepository.GetResponseIdsAsync(existing.Id, Arg.Any<CancellationToken>())
            .Returns([Guid.NewGuid(), Guid.NewGuid()]);

        var result = await fixture.Handler.ExecuteAsync(command, CancellationToken.None);

        Assert.Equal(existing.Id, result.SubmissionId);
        Assert.True(result.RequiresCoachReview);
        Assert.Equal(2, result.ResponseIds.Count);
        await fixture.OnboardingRepository.DidNotReceiveWithAnyArgs().SaveSubmissionAsync(
            default!, default!, default, default, default, default, default);
    }

    [Fact]
    public async Task Submit__GivenOperationIdWithDifferentPayload__RejectsReuse()
    {
        var fixture = CreateFixture();
        var command = ValidCommand(fixture);
        var existing = OnboardingSubmission.Create(
            fixture.Student.Id,
            command.OperationId,
            "{}",
            "[]",
            DateTime.UtcNow);
        fixture.OnboardingRepository
            .GetByOperationIdAsync(fixture.Student.Id, command.OperationId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Handler.ExecuteAsync(command, CancellationToken.None));

        Assert.Contains("different onboarding submission", exception.Message, StringComparison.OrdinalIgnoreCase);
        await fixture.OnboardingRepository.DidNotReceiveWithAnyArgs().SaveSubmissionAsync(
            default!, default!, default, default, default, default, default);
    }

    private static Fixture CreateFixture()
    {
        var questionnaireRepository = Substitute.For<IQuestionnaireRepository>();
        var ruleRepository = Substitute.For<IMatchingRuleRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var workoutLogRepository = Substitute.For<IWorkoutLogRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var plan = CreatePublishedPlan();
        var questions = OnboardingQuestionCatalog.Questions
            .Select(definition => Questionnaire.Create(
                definition.Question,
                definition.QuestionNumber,
                JsonSerializer.Serialize(definition.Options)))
            .ToList();

        questionnaireRepository.GetActiveAsync(Arg.Any<CancellationToken>()).Returns(questions);
        ruleRepository.GetActiveByPriorityAsync(Arg.Any<CancellationToken>())
            .Returns([]);
        userRepository.GetByIdAsync(student.Id, Arg.Any<CancellationToken>()).Returns(student);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);

        var handler = new SubmitOnboardingCommandHandler(
            questionnaireRepository,
            ruleRepository,
            planRepository,
            enrollmentRepository,
            workoutLogRepository,
            userRepository,
            onboardingRepository);
        return new Fixture(
            handler,
            ruleRepository,
            planRepository,
            enrollmentRepository,
            workoutLogRepository,
            onboardingRepository,
            student,
            plan);
    }

    private static SubmitOnboardingCommand ValidCommand(Fixture fixture) => new(
        fixture.Student.Id,
        Guid.NewGuid(),
        new Dictionary<string, string>
        {
            [OnboardingQuestionCatalog.FitnessLevel] = "Beginner",
            [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength",
            [OnboardingQuestionCatalog.TrainingFrequency] = "3",
            [OnboardingQuestionCatalog.Limitations] = "None",
            [OnboardingQuestionCatalog.Equipment] = "Dumbbells"
        },
        [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday]);

    private static OnboardingSubmission CreateMatchedSubmission(
        Guid studentId,
        Guid planId,
        Guid enrollmentId)
    {
        var submission = OnboardingSubmission.Create(
            studentId,
            Guid.NewGuid(),
            "{}",
            "[]",
            DateTime.UtcNow.AddDays(-1));
        submission.MarkMatched(planId, enrollmentId);
        return submission;
    }

    private static WorkoutPlan CreatePublishedPlan(string name = "Strength")
    {
        var plan = WorkoutPlan.Create(name, Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }

    private sealed record Fixture(
        SubmitOnboardingCommandHandler Handler,
        IMatchingRuleRepository RuleRepository,
        IWorkoutPlanRepository PlanRepository,
        IPlanEnrollmentRepository EnrollmentRepository,
        IWorkoutLogRepository WorkoutLogRepository,
        IOnboardingRepository OnboardingRepository,
        User Student,
        WorkoutPlan Plan);
}
