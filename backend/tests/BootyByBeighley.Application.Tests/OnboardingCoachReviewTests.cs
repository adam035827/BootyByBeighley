using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Onboarding;
using BootyByBeighley.Application.Features.Onboarding.Commands;
using BootyByBeighley.Application.Features.Onboarding.Queries;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Domain.Users;
using BootyByBeighley.Domain.WorkoutPlans;
using NSubstitute;

namespace BootyByBeighley.Application.Tests;

public sealed class OnboardingCoachReviewTests
{
    [Fact]
    public async Task Reviews__GivenPendingSubmission__ReturnsStudentAndSubmittedAnswers()
    {
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var answers = new Dictionary<string, string>
        {
            [OnboardingQuestionCatalog.PrimaryGoal] = "Build strength"
        };
        var submission = CreatePendingSubmission(student.Id, answers);
        onboardingRepository.GetPendingCoachReviewsAsync(Arg.Any<CancellationToken>())
            .Returns([submission]);
        userRepository.GetByIdAsync(student.Id, Arg.Any<CancellationToken>()).Returns(student);
        var handler = new GetOnboardingReviewsQueryHandler(
            onboardingRepository,
            userRepository,
            Substitute.For<IWorkoutPlanRepository>());

        var result = await handler.ExecuteAsync(new GetOnboardingReviewsQuery(), CancellationToken.None);

        var review = Assert.Single(result);
        Assert.Equal(submission.Id, review.Id);
        Assert.Equal("Sam Student", review.StudentName);
        Assert.Equal(student.Email, review.StudentEmail);
        Assert.Equal("Build strength", review.Answers[OnboardingQuestionCatalog.PrimaryGoal]);
        Assert.Equal(3, review.SelectedTrainingDays.Count);
    }

    [Fact]
    public async Task Assign__GivenPendingReviewAndPublishedPlan__TransitionsToMatchedEnrollment()
    {
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var workoutLogRepository = Substitute.For<IWorkoutLogRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var coach = User.CreateCoach("coach@example.com", "hash", "Casey", "Coach");
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var pending = CreatePendingSubmission(student.Id, new Dictionary<string, string>());
        var oldPlan = CreatePublishedPlan("Strength");
        var priorEnrollment = PlanEnrollment.Create(
            student.Id,
            oldPlan.Id,
            pendingDays,
            oldPlan.DurationWeeks,
            DateTime.UtcNow.AddDays(-14));
        var priorSubmission = OnboardingSubmission.Create(
            student.Id,
            Guid.NewGuid(),
            "{}",
            JsonSerializer.Serialize(pendingDays),
            DateTime.UtcNow.AddDays(-14));
        priorSubmission.MarkMatched(oldPlan.Id, priorEnrollment.Id);
        var targetPlan = CreatePublishedPlan("Conditioning");

        onboardingRepository.GetByIdAsync(pending.Id, Arg.Any<CancellationToken>()).Returns(pending);
        onboardingRepository.GetLatestMatchedAsync(student.Id, Arg.Any<CancellationToken>())
            .Returns(priorSubmission);
        enrollmentRepository.GetByIdAsync(priorEnrollment.Id, Arg.Any<CancellationToken>())
            .Returns(priorEnrollment);
        planRepository.GetByIdAsync(targetPlan.Id, Arg.Any<CancellationToken>()).Returns(targetPlan);
        userRepository.GetByIdAsync(coach.Id, Arg.Any<CancellationToken>()).Returns(coach);
        var handler = new AssignOnboardingReviewCommandHandler(
            onboardingRepository,
            enrollmentRepository,
            planRepository,
            workoutLogRepository,
            userRepository);

        var result = await handler.ExecuteAsync(
            new AssignOnboardingReviewCommand(
                pending.Id,
                coach.Id,
                targetPlan.Id,
                DateOnly.FromDateTime(DateTime.UtcNow)),
            CancellationToken.None);

        Assert.Equal(OnboardingSubmissionStatus.Matched, pending.Status);
        Assert.Equal(targetPlan.Id, pending.MatchedPlanId);
        Assert.Equal(result.Enrollment!.Id, pending.EnrollmentId);
        Assert.Equal(PlanEnrollmentStatus.Archived, priorEnrollment.Status);
        await onboardingRepository.Received(1).ResolveCoachReviewAsync(
            pending,
            Arg.Is<PlanEnrollment?>(enrollment => enrollment != null && enrollment.WorkoutPlanId == targetPlan.Id),
            Arg.Any<PlanEnrollment?>(),
            priorEnrollment,
            Arg.Any<PlanEnrollment?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Assign__GivenPhaseRecommendation__ApprovesWithoutCreatingEnrollment()
    {
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var enrollmentRepository = Substitute.For<IPlanEnrollmentRepository>();
        var planRepository = Substitute.For<IWorkoutPlanRepository>();
        var userRepository = Substitute.For<IUserRepository>();
        var coach = User.CreateCoach("coach@example.com", "hash", "Casey", "Coach");
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var plan = CreatePublishedPlan("Build");
        var recommendation = CreatePendingSubmission(student.Id, new Dictionary<string, string>());
        recommendation.RequestPhaseCoachApproval(plan.Id, null);
        onboardingRepository.GetByIdAsync(recommendation.Id, Arg.Any<CancellationToken>())
            .Returns(recommendation);
        userRepository.GetByIdAsync(coach.Id, Arg.Any<CancellationToken>()).Returns(coach);
        planRepository.GetByIdAsync(plan.Id, Arg.Any<CancellationToken>()).Returns(plan);
        var handler = new AssignOnboardingReviewCommandHandler(
            onboardingRepository,
            enrollmentRepository,
            planRepository,
            Substitute.For<IWorkoutLogRepository>(),
            userRepository);

        var result = await handler.ExecuteAsync(
            new AssignOnboardingReviewCommand(
                recommendation.Id,
                coach.Id,
                plan.Id,
                DateOnly.FromDateTime(DateTime.UtcNow)),
            CancellationToken.None);

        Assert.True(result.RequiresStudentAcceptance);
        Assert.Null(result.Enrollment);
        Assert.Equal(OnboardingSubmissionStatus.PhaseStudentAcceptance, recommendation.Status);
        await onboardingRepository.Received(1).ResolveCoachReviewAsync(
            recommendation, null, null, null, null, Arg.Any<CancellationToken>());
        await enrollmentRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Status__GivenLatestPendingSubmission__RequiresCoachReview()
    {
        var onboardingRepository = Substitute.For<IOnboardingRepository>();
        var questionnaireHandler = Substitute.For<IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>>>();
        var student = User.CreateStudent("student@example.com", "hash", "Sam", "Student");
        var pending = CreatePendingSubmission(student.Id, new Dictionary<string, string>());
        onboardingRepository.GetLatestAsync(student.Id, Arg.Any<CancellationToken>()).Returns(pending);
        questionnaireHandler.ExecuteAsync(Arg.Any<GetActiveQuestionnaireQuery>(), Arg.Any<CancellationToken>())
            .Returns([]);
        var handler = new GetOnboardingStatusQueryHandler(
            onboardingRepository,
            questionnaireHandler,
            Substitute.For<IWorkoutPlanRepository>());

        var status = await handler.ExecuteAsync(new GetOnboardingStatusQuery(student.Id), CancellationToken.None);

        Assert.True(status.HasSubmission);
        Assert.False(status.RequiresOnboarding);
        Assert.True(status.RequiresCoachReview);
        Assert.False(status.IsComplete);
        Assert.Equal(pending.Id, status.LatestSubmission?.Id);
    }

    private static readonly List<DayOfWeek> pendingDays =
        [DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday];

    private static OnboardingSubmission CreatePendingSubmission(
        Guid studentId,
        Dictionary<string, string> answers) => OnboardingSubmission.Create(
            studentId,
            Guid.NewGuid(),
            JsonSerializer.Serialize(answers),
            JsonSerializer.Serialize(pendingDays),
            DateTime.UtcNow);

    private static WorkoutPlan CreatePublishedPlan(string name)
    {
        var plan = WorkoutPlan.Create(name, Difficulty.Intermediate, 6, 3);
        var workout = plan.AddWorkout("Day A", 45);
        workout.AddMovement(Guid.NewGuid(), 3, 10, 60);
        plan.Publish();
        return plan;
    }
}
