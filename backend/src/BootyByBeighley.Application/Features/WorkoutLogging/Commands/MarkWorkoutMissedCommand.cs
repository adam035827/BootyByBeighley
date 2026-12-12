using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutLogs;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Commands;

public record MarkWorkoutMissedCommand(
    Guid StudentId,
    Guid PlanEnrollmentId,
    Guid WorkoutId,
    [StringLength(500)] string? Reason,
    [StringLength(1000)] string? Notes,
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
    }
}

public sealed class MarkWorkoutMissedCommandHandler(
    IWorkoutLogRepository logRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository)
    : ICommandHandler<MarkWorkoutMissedCommand, WorkoutLogEntryDto>
{
    public async Task<WorkoutLogEntryDto> ExecuteAsync(
        MarkWorkoutMissedCommand command,
        CancellationToken ct)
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
            return ToDto(existing);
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
        if (workoutIndex is null || orderedWorkouts[workoutIndex.Value].Id != command.WorkoutId)
            throw new ArgumentException("The workout does not match the scheduled occurrence.");

        var existingOccurrence = await logRepository.GetByScheduledOccurrenceAsync(
            command.StudentId,
            command.PlanEnrollmentId,
            command.ScheduledDate,
            ct);
        if (existingOccurrence is not null)
            return ToDto(existingOccurrence);

        var logEntry = WorkoutLogEntry.CreateMissed(
            command.StudentId,
            command.WorkoutId,
            command.PlanEnrollmentId,
            command.OperationId,
            command.ScheduledDate,
            command.Reason,
            command.Notes);

        var saved = await logRepository.SaveCompletionAsync(
            logEntry,
            new Dictionary<Guid, decimal>(),
            ct);
        return ToDto(saved.LogEntry);
    }

    private static WorkoutLogEntryDto ToDto(WorkoutLogEntry logEntry) =>
        new(
            logEntry.Id,
            logEntry.CompletedAt,
            logEntry.Status.ToString(),
            []);
}
