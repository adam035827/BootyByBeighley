using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using PlanEnrollmentEntity = BootyByBeighley.Domain.PlanEnrollments.PlanEnrollment;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record AssignOnboardingReviewCommand(
    Guid SubmissionId,
    Guid CoachId,
    Guid TargetWorkoutPlanId,
    DateOnly StartDate) : ICommand<OnboardingReviewAssignmentDto>;

public sealed record OnboardingReviewAssignmentDto(
    Guid SubmissionId,
    Guid StudentId,
    Guid PlanId,
    PlanEnrollmentDto? Enrollment,
    bool RequiresStudentAcceptance);

public sealed class AssignOnboardingReviewCommandHandler(
    IOnboardingRepository onboardingRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository,
    IWorkoutLogRepository workoutLogRepository,
    IUserRepository userRepository)
    : ICommandHandler<AssignOnboardingReviewCommand, OnboardingReviewAssignmentDto>
{
    public async Task<OnboardingReviewAssignmentDto> ExecuteAsync(
        AssignOnboardingReviewCommand command,
        CancellationToken ct)
    {
        if (command.SubmissionId == Guid.Empty)
            throw new ArgumentException("A submission id is required.", nameof(command.SubmissionId));
        if (command.TargetWorkoutPlanId == Guid.Empty)
            throw new ArgumentException("A workout plan id is required.", nameof(command.TargetWorkoutPlanId));
        if (command.StartDate == default)
            throw new ArgumentException("A start date is required.", nameof(command.StartDate));

        var coach = await userRepository.GetByIdAsync(command.CoachId, ct)
            ?? throw new KeyNotFoundException("The coach was not found.");
        if (coach.Role != UserRole.Coach)
            throw new ArgumentException("The reviewer must be a coach.", nameof(command.CoachId));

        var submission = await onboardingRepository.GetByIdAsync(command.SubmissionId, ct)
            ?? throw new KeyNotFoundException("The onboarding submission was not found.");
        if (submission.Status is not (OnboardingSubmissionStatus.CoachReview or
            OnboardingSubmissionStatus.PhaseCoachApproval))
            throw new InvalidOperationException("The onboarding submission is no longer pending review.");

        var plan = await planRepository.GetByIdAsync(command.TargetWorkoutPlanId, ct)
            ?? throw new KeyNotFoundException("The workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The workout plan must be published.");

        var selectedDays = JsonSerializer.Deserialize<List<DayOfWeek>>(submission.SelectedTrainingDaysJson) ?? [];
        if (selectedDays.Count != plan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException(
                $"The student's selected days do not match the plan frequency of {plan.TrainingFrequencyDaysPerWeek}.",
                nameof(command.TargetWorkoutPlanId));

        if (submission.Status == OnboardingSubmissionStatus.PhaseCoachApproval)
        {
            submission.ApprovePhaseRecommendation(plan.Id, command.CoachId, DateTime.UtcNow);
            await onboardingRepository.ResolveCoachReviewAsync(
                submission,
                null,
                null,
                null,
                null,
                ct);
            return new OnboardingReviewAssignmentDto(
                submission.Id,
                submission.UserId,
                plan.Id,
                null,
                true);
        }

        var latestMatched = await onboardingRepository.GetLatestMatchedAsync(submission.UserId, ct);
        PlanEnrollmentEntity? priorEnrollment = null;
        if (latestMatched?.EnrollmentId is Guid priorEnrollmentId)
            priorEnrollment = await enrollmentRepository.GetByIdAsync(priorEnrollmentId, ct);

        PlanEnrollmentEntity? enrollmentToAdd = null;
        PlanEnrollmentEntity? enrollmentToRevise = null;
        PlanEnrollmentEntity? enrollmentToArchive = null;
        PlanEnrollmentEntity? replacementEnrollment = null;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = command.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var ownedEnrollment = priorEnrollment is { Status: PlanEnrollmentStatus.Active } &&
            priorEnrollment.WorkoutPlanId == plan.Id
                ? priorEnrollment
                : null;

        if (priorEnrollment is { Status: PlanEnrollmentStatus.Active } &&
            priorEnrollment.WorkoutPlanId != plan.Id)
        {
            priorEnrollment.Archive();
            enrollmentToArchive = priorEnrollment;
        }

        var currentEnrollment = ownedEnrollment ?? await enrollmentRepository.GetActiveByStudentAndPlanAsync(
            submission.UserId,
            plan.Id,
            ct);
        if (currentEnrollment is null)
        {
            if (command.StartDate < today)
                throw new ArgumentException("A new assignment must start today or later.", nameof(command.StartDate));

            currentEnrollment = PlanEnrollmentEntity.Create(
                submission.UserId,
                plan.Id,
                selectedDays,
                plan.DurationWeeks,
                startDate);
            enrollmentToAdd = currentEnrollment;
        }
        else if (!currentEnrollment.HasSameSchedule(selectedDays, plan.DurationWeeks, startDate))
        {
            if (currentEnrollment.Id != priorEnrollment?.Id)
                throw new InvalidOperationException(
                    "The selected plan already has an active coach assignment with a different schedule.");

            var hasLogs = await workoutLogRepository.HasLogsForEnrollmentAsync(currentEnrollment.Id, ct);
            if (hasLogs)
            {
                if (command.StartDate < today)
                    throw new ArgumentException("A replacement assignment must start today or later.", nameof(command.StartDate));

                currentEnrollment.Archive();
                enrollmentToArchive = currentEnrollment;
                currentEnrollment = PlanEnrollmentEntity.Create(
                    submission.UserId,
                    plan.Id,
                    selectedDays,
                    plan.DurationWeeks,
                    startDate);
                replacementEnrollment = currentEnrollment;
            }
            else
            {
                var existingStart = DateOnly.FromDateTime(currentEnrollment.StartDate);
                if (command.StartDate < today && command.StartDate != existingStart)
                    throw new ArgumentException("A revised assignment cannot move its start date into the past.", nameof(command.StartDate));

                currentEnrollment.Revise(selectedDays, plan.DurationWeeks, startDate);
                enrollmentToRevise = currentEnrollment;
            }
        }

        submission.AssignByCoach(plan.Id, currentEnrollment.Id, command.CoachId, DateTime.UtcNow);
        await onboardingRepository.ResolveCoachReviewAsync(
            submission,
            enrollmentToAdd,
            enrollmentToRevise,
            enrollmentToArchive,
            replacementEnrollment,
            ct);

        return new OnboardingReviewAssignmentDto(
            submission.Id,
            submission.UserId,
            plan.Id,
            ToDto(currentEnrollment),
            false);
    }

    private static PlanEnrollmentDto ToDto(PlanEnrollmentEntity enrollment) => new(
        enrollment.Id,
        enrollment.UserId,
        enrollment.WorkoutPlanId,
        enrollment.StartDate,
        enrollment.PlannedEndDate,
        enrollment.GetSelectedTrainingDays().ToList(),
        enrollment.Status.ToString());
}
