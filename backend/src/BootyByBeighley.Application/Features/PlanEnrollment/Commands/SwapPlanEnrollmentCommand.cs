using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Commands;

public record SwapPlanEnrollmentCommand(
    Guid PlanEnrollmentId,
    Guid WorkoutPlanId,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays,
    DateOnly StartDate) : ICommand<PlanEnrollmentDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (PlanEnrollmentId == Guid.Empty)
            yield return new ValidationResult("A plan enrollment id is required.", [nameof(PlanEnrollmentId)]);
        if (WorkoutPlanId == Guid.Empty)
            yield return new ValidationResult("A workout plan id is required.", [nameof(WorkoutPlanId)]);
        if (SelectedTrainingDays?.Any(day => !Enum.IsDefined(day)) == true)
            yield return new ValidationResult("Only valid weekdays may be selected.", [nameof(SelectedTrainingDays)]);
        if (SelectedTrainingDays is not null &&
            SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
        if (StartDate == default)
            yield return new ValidationResult("A start date is required.", [nameof(StartDate)]);
    }
}

public sealed class SwapPlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository)
    : ICommandHandler<SwapPlanEnrollmentCommand, PlanEnrollmentDto>
{
    public async Task<PlanEnrollmentDto> ExecuteAsync(
        SwapPlanEnrollmentCommand command,
        CancellationToken ct)
    {
        ValidateRequest(command);

        var existing = await enrollmentRepository.GetByIdAsync(command.PlanEnrollmentId, ct)
            ?? throw new KeyNotFoundException("The plan enrollment was not found.");
        if (existing.WorkoutPlanId == command.WorkoutPlanId)
            throw new ArgumentException("The replacement plan must be different from the current plan.", nameof(command.WorkoutPlanId));

        var plan = await workoutPlanRepository.GetByIdAsync(command.WorkoutPlanId, ct)
            ?? throw new KeyNotFoundException("The workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The workout plan is not published.");
        if (command.SelectedTrainingDays.Count != plan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException(
                $"The plan requires exactly {plan.TrainingFrequencyDaysPerWeek} training days.",
                nameof(command.SelectedTrainingDays));
        if (command.StartDate < DateOnly.FromDateTime(DateTime.UtcNow))
            throw new ArgumentException("A replacement assignment must start today or later in UTC.", nameof(command.StartDate));

        var replacement = Domain.PlanEnrollments.PlanEnrollment.Create(
            existing.UserId,
            plan.Id,
            command.SelectedTrainingDays,
            plan.DurationWeeks,
            command.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        existing.Archive();
        await enrollmentRepository.ReplaceActiveAssignmentAsync(existing, replacement, ct);

        return new PlanEnrollmentDto(
            replacement.Id,
            replacement.UserId,
            replacement.WorkoutPlanId,
            replacement.StartDate,
            replacement.PlannedEndDate,
            replacement.GetSelectedTrainingDays().ToList(),
            replacement.Status.ToString());
    }

    private static void ValidateRequest(SwapPlanEnrollmentCommand command)
    {
        if (command.PlanEnrollmentId == Guid.Empty)
            throw new ArgumentException("A plan enrollment id is required.", nameof(command.PlanEnrollmentId));
        if (command.WorkoutPlanId == Guid.Empty)
            throw new ArgumentException("A workout plan id is required.", nameof(command.WorkoutPlanId));
        if (command.SelectedTrainingDays is null || command.SelectedTrainingDays.Count == 0)
            throw new ArgumentException("At least one training day is required.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Any(day => !Enum.IsDefined(day)))
            throw new ArgumentException("Only valid weekdays may be selected.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Distinct().Count() != command.SelectedTrainingDays.Count)
            throw new ArgumentException("Selected training days must be distinct.", nameof(command.SelectedTrainingDays));
        if (command.StartDate == default)
            throw new ArgumentException("A start date is required.", nameof(command.StartDate));
    }
}
