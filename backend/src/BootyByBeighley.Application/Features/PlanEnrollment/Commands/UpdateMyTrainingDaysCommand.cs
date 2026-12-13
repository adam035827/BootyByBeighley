using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Commands;

public record UpdateMyTrainingDaysCommand(
    Guid StudentId,
    Guid PlanEnrollmentId,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays
) : ICommand<PlanEnrollmentDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StudentId == Guid.Empty)
            yield return new ValidationResult("A student id is required.", [nameof(StudentId)]);
        if (PlanEnrollmentId == Guid.Empty)
            yield return new ValidationResult("A plan enrollment id is required.", [nameof(PlanEnrollmentId)]);
        if (SelectedTrainingDays?.Any(day => !Enum.IsDefined(day)) == true)
            yield return new ValidationResult("Only valid weekdays may be selected.", [nameof(SelectedTrainingDays)]);
        if (SelectedTrainingDays is not null &&
            SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
    }
}

public sealed class UpdateMyTrainingDaysCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository,
    IWorkoutLogRepository workoutLogRepository)
    : ICommandHandler<UpdateMyTrainingDaysCommand, PlanEnrollmentDto>
{
    public async Task<PlanEnrollmentDto> ExecuteAsync(
        UpdateMyTrainingDaysCommand command,
        CancellationToken ct)
    {
        if (command.StudentId == Guid.Empty)
            throw new ArgumentException("A student id is required.", nameof(command.StudentId));
        if (command.PlanEnrollmentId == Guid.Empty)
            throw new ArgumentException("A plan enrollment id is required.", nameof(command.PlanEnrollmentId));
        if (command.SelectedTrainingDays is null || command.SelectedTrainingDays.Count == 0)
            throw new ArgumentException("At least one training day is required.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Any(day => !Enum.IsDefined(day)))
            throw new ArgumentException("Only valid weekdays may be selected.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Distinct().Count() != command.SelectedTrainingDays.Count)
            throw new ArgumentException("Selected training days must be distinct.", nameof(command.SelectedTrainingDays));

        var enrollment = await enrollmentRepository.GetByIdAsync(command.PlanEnrollmentId, ct)
            ?? throw new KeyNotFoundException("The plan enrollment was not found.");
        if (enrollment.UserId != command.StudentId)
            throw new InvalidOperationException("The plan enrollment does not belong to this student.");
        if (enrollment.Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("Only an active plan enrollment can be changed.");

        var plan = await planRepository.GetByIdAsync(enrollment.WorkoutPlanId, ct)
            ?? throw new KeyNotFoundException("The workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The workout plan is not published.");
        if (command.SelectedTrainingDays.Count != plan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException(
                $"The plan requires exactly {plan.TrainingFrequencyDaysPerWeek} training days.",
                nameof(command.SelectedTrainingDays));

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var effectiveDate = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var existingStartDate = DateOnly.FromDateTime(enrollment.StartDate);
        var sameDays = enrollment.GetSelectedTrainingDays().ToHashSet()
            .SetEquals(command.SelectedTrainingDays);
        if (sameDays)
            return ToDto(enrollment);

        var hasLogs = await workoutLogRepository.HasLogsForEnrollmentAsync(enrollment.Id, ct);
        if (hasLogs || existingStartDate < today)
        {
            var replacement = Domain.PlanEnrollments.PlanEnrollment.Create(
                enrollment.UserId,
                enrollment.WorkoutPlanId,
                command.SelectedTrainingDays,
                plan.DurationWeeks,
                effectiveDate);
            enrollment.Archive();
            await enrollmentRepository.ReplaceActiveAssignmentAsync(enrollment, replacement, ct);
            enrollment = replacement;
        }
        else
        {
            enrollment.Revise(
                command.SelectedTrainingDays,
                plan.DurationWeeks,
                enrollment.StartDate);
            await enrollmentRepository.UpdateAsync(enrollment, ct);
        }

        return ToDto(enrollment);
    }

    private static PlanEnrollmentDto ToDto(Domain.PlanEnrollments.PlanEnrollment enrollment)
    {
        return new PlanEnrollmentDto(
            enrollment.Id,
            enrollment.UserId,
            enrollment.WorkoutPlanId,
            enrollment.StartDate,
            enrollment.PlannedEndDate,
            enrollment.GetSelectedTrainingDays().ToList(),
            enrollment.Status.ToString());
    }
}
