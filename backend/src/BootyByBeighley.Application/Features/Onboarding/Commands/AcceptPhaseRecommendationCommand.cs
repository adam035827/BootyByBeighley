using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.PlanEnrollment.Commands;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using PlanEnrollmentEntity = BootyByBeighley.Domain.PlanEnrollments.PlanEnrollment;

namespace BootyByBeighley.Application.Features.Onboarding.Commands;

public sealed record AcceptPhaseRecommendationCommand(Guid StudentId, Guid SubmissionId)
    : ICommand<PlanEnrollmentDto>;

public sealed class AcceptPhaseRecommendationCommandHandler(
    IOnboardingRepository onboardingRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository)
    : ICommandHandler<AcceptPhaseRecommendationCommand, PlanEnrollmentDto>
{
    public async Task<PlanEnrollmentDto> ExecuteAsync(
        AcceptPhaseRecommendationCommand command,
        CancellationToken ct)
    {
        var submission = await onboardingRepository.GetByIdAsync(command.SubmissionId, ct)
            ?? throw new KeyNotFoundException("The phase recommendation was not found.");
        if (submission.UserId != command.StudentId)
            throw new InvalidOperationException("The phase recommendation belongs to another student.");

        if (submission.Status == OnboardingSubmissionStatus.Matched && submission.EnrollmentId is Guid enrolledId)
        {
            var replay = await enrollmentRepository.GetByIdAsync(enrolledId, ct)
                ?? throw new KeyNotFoundException("The accepted enrollment was not found.");
            return ToDto(replay);
        }

        if (submission.Status != OnboardingSubmissionStatus.PhaseStudentAcceptance ||
            submission.MatchedPlanId is not Guid planId ||
            submission.SourceEnrollmentId is not Guid sourceEnrollmentId)
            throw new InvalidOperationException("The phase recommendation is not ready for acceptance.");

        var sourceEnrollment = await enrollmentRepository.GetByIdAsync(sourceEnrollmentId, ct)
            ?? throw new KeyNotFoundException("The current plan enrollment was not found.");
        if (sourceEnrollment.UserId != command.StudentId ||
            sourceEnrollment.Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("The source enrollment is no longer active.");

        var plan = await planRepository.GetByIdAsync(planId, ct)
            ?? throw new KeyNotFoundException("The recommended plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The recommended plan is no longer published.");

        var selectedDays = JsonSerializer.Deserialize<List<DayOfWeek>>(
            submission.SelectedTrainingDaysJson) ?? [];
        if (selectedDays.Count != plan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException("The recommendation no longer matches the student's training days.");

        if (sourceEnrollment.WorkoutPlanId == plan.Id)
        {
            submission.AcceptPhaseRecommendation(sourceEnrollment.Id);
            await onboardingRepository.ResolveCoachReviewAsync(
                submission, null, null, null, null, ct);
            return ToDto(sourceEnrollment);
        }

        var existingTarget = await enrollmentRepository.GetActiveByStudentAndPlanAsync(
            command.StudentId, plan.Id, ct);
        if (existingTarget is not null)
            throw new InvalidOperationException("The student already has an active enrollment in this plan.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var sourceEnd = DateOnly.FromDateTime(sourceEnrollment.PlannedEndDate);
        var startDate = (sourceEnd >= today ? sourceEnd.AddDays(1) : today)
            .ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var replacement = PlanEnrollmentEntity.Create(
            command.StudentId,
            plan.Id,
            selectedDays,
            plan.DurationWeeks,
            startDate);
        PlanEnrollmentEntity? expiredSource = null;
        if (sourceEnd < today)
        {
            sourceEnrollment.Complete();
            expiredSource = sourceEnrollment;
        }

        submission.AcceptPhaseRecommendation(replacement.Id);
        await onboardingRepository.ResolveCoachReviewAsync(
            submission,
            replacement,
            null,
            expiredSource,
            null,
            ct);
        return ToDto(replacement);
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
