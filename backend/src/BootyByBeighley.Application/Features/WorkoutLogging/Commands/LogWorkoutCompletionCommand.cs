using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Commands;

public record LogWorkoutCompletionCommand(
    Guid StudentId,
    Guid WorkoutId,
    Guid PlanEnrollmentId,
    [Required, MinLength(1)] List<LoggedSetInput> LoggedSets,
    [StringLength(1000)] string? Notes,
    DateTime? CompletedAt,
    Guid OperationId,
    DateOnly ScheduledDate
) : ICommand<WorkoutLogEntryDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
            yield return new ValidationResult("An operation id is required.", [nameof(OperationId)]);
        if (ScheduledDate == default)
            yield return new ValidationResult("A scheduled date is required.", [nameof(ScheduledDate)]);
        else if (ScheduledDate > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
            yield return new ValidationResult("A future workout occurrence cannot be logged.", [nameof(ScheduledDate)]);

        if (CompletedAt is { } completedAt)
        {
            if (completedAt.Kind != DateTimeKind.Utc)
                yield return new ValidationResult("CompletedAt must be UTC.", [nameof(CompletedAt)]);
            else if (completedAt > DateTime.UtcNow)
                yield return new ValidationResult("CompletedAt cannot be in the future.", [nameof(CompletedAt)]);
        }
    }
}

public record LoggedSetInput(
    Guid WorkoutMovementId,
    [Range(1, 20)] int SetNumber,
    [Range(0, 1000)] int RepsCompleted,
    [Range(typeof(decimal), "0", "500")] decimal? WeightUsed,
    [Range(0, 3600)] int? DurationSeconds);

public sealed class LogWorkoutCompletionCommandHandler(
    IWorkoutLogRepository logRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository)
    : ICommandHandler<LogWorkoutCompletionCommand, WorkoutLogEntryDto>
{
    public async Task<WorkoutLogEntryDto> ExecuteAsync(
        LogWorkoutCompletionCommand command, CancellationToken ct)
    {
        if (command.ScheduledDate == default ||
            command.ScheduledDate > DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1))
            throw new ArgumentException("The scheduled workout occurrence is invalid.");

        var existing = await logRepository.GetByOperationIdAsync(
            command.StudentId,
            command.OperationId,
            ct);
        if (existing is not null)
        {
            if (existing.PlanEnrollmentId != command.PlanEnrollmentId ||
                existing.WorkoutId != command.WorkoutId ||
                existing.ScheduledDate != command.ScheduledDate)
                throw new ArgumentException("The operation id belongs to a different workout occurrence.");
            return ToDto(existing, []);
        }

        var enrollment = await enrollmentRepository.GetByIdAsync(command.PlanEnrollmentId, ct)
            ?? throw new InvalidOperationException("Plan enrollment was not found.");
        if (enrollment.UserId != command.StudentId)
            throw new InvalidOperationException("The plan enrollment does not belong to this student.");
        if (enrollment.Status != PlanEnrollmentStatus.Active)
            throw new InvalidOperationException("The plan enrollment is not active.");

        var plan = await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct)
            ?? throw new InvalidOperationException("The workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The workout plan is not published.");

        var orderedWorkouts = plan.Workouts.OrderBy(candidate => candidate.Order).ToList();
        var workoutIndex = enrollment.GetScheduledWorkoutIndex(
            command.ScheduledDate,
            orderedWorkouts.Count);
        var workout = workoutIndex is null
            ? null
            : orderedWorkouts[workoutIndex.Value];
        if (workout is null || workout.Id != command.WorkoutId)
            throw new ArgumentException("The workout does not match the scheduled occurrence.");

        var existingOccurrence = await logRepository.GetByScheduledOccurrenceAsync(
            command.StudentId,
            command.PlanEnrollmentId,
            command.ScheduledDate,
            ct);
        if (existingOccurrence is not null)
            return ToDto(existingOccurrence, []);

        var duplicateSet = command.LoggedSets
            .GroupBy(set => (set.WorkoutMovementId, set.SetNumber))
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicateSet is not null)
            throw new ArgumentException("Each workout movement set number can only be logged once.");

        var workoutMovements = workout.Movements.ToDictionary(movement => movement.Id);
        var unknownMovement = command.LoggedSets.FirstOrDefault(
            set => !workoutMovements.ContainsKey(set.WorkoutMovementId));
        if (unknownMovement is not null)
            throw new ArgumentException("A logged set references a movement that is not part of the workout.");

        var loggedSetEntries = command.LoggedSets
            .Select(set => WorkoutLogSetEntry.Create(
                Guid.Empty,
                set.WorkoutMovementId,
                set.SetNumber,
                set.RepsCompleted,
                set.WeightUsed,
                set.DurationSeconds))
            .ToList();

        var logEntry = WorkoutLogEntry.CreateCompleted(
            command.StudentId,
            command.WorkoutId,
            command.PlanEnrollmentId,
            loggedSetEntries,
            command.ScheduledDate,
            command.Notes,
            command.CompletedAt,
            command.OperationId);

        var maxWeightByMovement = command.LoggedSets
            .Where(set => set.WeightUsed is > 0)
            .GroupBy(set => workoutMovements[set.WorkoutMovementId].MovementId)
            .ToDictionary(
                group => group.Key,
                group => group.Max(set => set.WeightUsed!.Value));

        var saved = await logRepository.SaveCompletionAsync(logEntry, maxWeightByMovement, ct);
        return ToDto(
            saved.LogEntry,
            saved.PersonalRecordChanges.Select(change =>
                new PersonalRecordDetectionDto(change.MovementId, change.Weight)));
    }

    private static WorkoutLogEntryDto ToDto(
        WorkoutLogEntry logEntry,
        IEnumerable<PersonalRecordDetectionDto> newPRs)
    {
        return new WorkoutLogEntryDto(
            logEntry.Id,
            logEntry.CompletedAt,
            logEntry.Status.ToString(),
            newPRs.ToList());
    }
}

public record WorkoutLogEntryDto(
    Guid Id,
    DateTime CompletedAt,
    string Status,
    List<PersonalRecordDetectionDto> NewPRs);

public record PersonalRecordDetectionDto(Guid MovementId, decimal Weight);
