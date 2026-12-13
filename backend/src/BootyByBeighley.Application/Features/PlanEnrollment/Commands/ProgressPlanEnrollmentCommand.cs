using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Commands;

public sealed record ProgressPlanEnrollmentCommand(
    Guid StudentId,
    Guid PlanEnrollmentId,
    Guid OperationId,
    PlanProgressionChoice Choice,
    List<DayOfWeek> SelectedTrainingDays) : ICommand<PlanEnrollmentDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StudentId == Guid.Empty)
            yield return new ValidationResult("A student id is required.", [nameof(StudentId)]);
        if (PlanEnrollmentId == Guid.Empty)
            yield return new ValidationResult("A plan enrollment id is required.", [nameof(PlanEnrollmentId)]);
        if (OperationId == Guid.Empty)
            yield return new ValidationResult("An operation id is required.", [nameof(OperationId)]);
        if (!Enum.IsDefined(Choice))
            yield return new ValidationResult("A valid progression choice is required.", [nameof(Choice)]);
        if (SelectedTrainingDays is null || SelectedTrainingDays.Count == 0)
            yield return new ValidationResult("At least one training day is required.", [nameof(SelectedTrainingDays)]);
        else if (SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
    }
}

public sealed class ProgressPlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository)
    : ICommandHandler<ProgressPlanEnrollmentCommand, PlanEnrollmentDto>
{
    public async Task<PlanEnrollmentDto> ExecuteAsync(
        ProgressPlanEnrollmentCommand command,
        CancellationToken ct)
    {
        ValidateRequest(command);
        var replay = await enrollmentRepository.GetByProgressionOperationAsync(
            command.StudentId,
            command.OperationId,
            ct);
        if (replay is not null)
        {
            if (replay.ProgressedFromEnrollmentId != command.PlanEnrollmentId ||
                replay.ProgressionChoice != command.Choice ||
                !replay.GetSelectedTrainingDays().ToHashSet().SetEquals(command.SelectedTrainingDays))
            {
                throw new ArgumentException(
                    "The operation id belongs to a different plan progression.",
                    nameof(command.OperationId));
            }

            return ToDto(replay);
        }

        var enrollment = await enrollmentRepository.GetByIdAsync(command.PlanEnrollmentId, ct)
            ?? throw new KeyNotFoundException("The plan enrollment was not found.");
        if (enrollment.UserId != command.StudentId)
            throw new InvalidOperationException("The plan enrollment does not belong to this student.");
        if (enrollment.Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active plan enrollment can be progressed.");

        var currentPlan = await planRepository.GetByIdAsync(enrollment.WorkoutPlanId, ct)
            ?? throw new KeyNotFoundException("The current workout plan was not found.");
        var targetPlan = currentPlan;
        if (command.Choice == PlanProgressionChoice.AdvanceNextPhase)
        {
            if (currentPlan.NextPhasePlanId is not Guid nextPlanId)
                throw new ArgumentException("This plan does not have a next phase.", nameof(command.Choice));
            targetPlan = await planRepository.GetByIdAsync(nextPlanId, ct)
                ?? throw new KeyNotFoundException("The next phase plan was not found.");
        }

        if (!targetPlan.IsPublished)
            throw new InvalidOperationException("The target workout plan is not published.");
        if (command.SelectedTrainingDays.Count != targetPlan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException(
                $"The target plan requires exactly {targetPlan.TrainingFrequencyDaysPerWeek} training days.",
                nameof(command.SelectedTrainingDays));

        var existingTarget = await enrollmentRepository.GetActiveByStudentAndPlanAsync(
            command.StudentId,
            targetPlan.Id,
            ct);
        if (existingTarget is not null && existingTarget.Id != enrollment.Id)
            return ToDto(existingTarget);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var endDate = DateOnly.FromDateTime(enrollment.PlannedEndDate);
        if (endDate.DayNumber - today.DayNumber > 14)
            throw new InvalidOperationException("Progression is only available in the final two weeks of a plan.");

        var startDate = (endDate < today ? today : endDate.AddDays(1))
            .ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        if (command.Choice == PlanProgressionChoice.RenewCurrent && endDate >= today)
            throw new InvalidOperationException("The current plan can be renewed after it ends.");

        var replacement = Domain.PlanEnrollments.PlanEnrollment.Create(
            command.StudentId,
            targetPlan.Id,
            command.SelectedTrainingDays,
            targetPlan.DurationWeeks,
            startDate);
        replacement.MarkProgression(enrollment.Id, command.OperationId, command.Choice);
        if (endDate < today)
            enrollment.Complete();
        await enrollmentRepository.ReplaceActiveAssignmentAsync(enrollment, replacement, ct);
        return ToDto(replacement);
    }

    private static void ValidateRequest(ProgressPlanEnrollmentCommand command)
    {
        if (command.StudentId == Guid.Empty || command.PlanEnrollmentId == Guid.Empty || command.OperationId == Guid.Empty)
            throw new ArgumentException("Student, enrollment, and operation ids are required.");
        if (!Enum.IsDefined(command.Choice))
            throw new ArgumentException("A valid progression choice is required.", nameof(command.Choice));
        if (command.SelectedTrainingDays is null || command.SelectedTrainingDays.Count == 0)
            throw new ArgumentException("At least one training day is required.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Distinct().Count() != command.SelectedTrainingDays.Count)
            throw new ArgumentException("Selected training days must be distinct.", nameof(command.SelectedTrainingDays));
    }

    private static PlanEnrollmentDto ToDto(Domain.PlanEnrollments.PlanEnrollment enrollment) => new(
        enrollment.Id,
        enrollment.UserId,
        enrollment.WorkoutPlanId,
        enrollment.StartDate,
        enrollment.PlannedEndDate,
        enrollment.GetSelectedTrainingDays().ToList(),
        enrollment.Status.ToString());
}
