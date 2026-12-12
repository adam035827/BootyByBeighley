using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.WorkoutLogs;

public class WorkoutLogEntry : Entity
{
    public Guid UserId { get; private set; }
    public Guid WorkoutId { get; private set; }
    public Guid PlanEnrollmentId { get; private set; }
    public Guid? OperationId { get; private set; }
    public DateOnly? ScheduledDate { get; private set; }
    public DateTime CompletedAt { get; private set; }
    public string? Notes { get; private set; }
    public WorkoutStatus Status { get; private set; }
    public string? MissedReason { get; private set; }

    // Navigation property
    public IReadOnlyList<WorkoutLogSetEntry> LoggedSets { get; private set; } = new List<WorkoutLogSetEntry>();

    private WorkoutLogEntry() { }

    public static WorkoutLogEntry CreateCompleted(
        Guid userId,
        Guid workoutId,
        Guid planEnrollmentId,
        List<WorkoutLogSetEntry> loggedSets,
        DateOnly scheduledDate,
        string? notes = null,
        DateTime? completedAt = null,
        Guid? operationId = null)
    {
        if (scheduledDate == default)
            throw new ArgumentException("ScheduledDate is required", nameof(scheduledDate));
        if (loggedSets == null || loggedSets.Count == 0)
            throw new ArgumentException("LoggedSets cannot be empty for completed workout", nameof(loggedSets));

        var completionTime = completedAt ?? DateTime.UtcNow;
        if (completionTime.Kind != DateTimeKind.Utc)
            throw new ArgumentException("CompletedAt must be UTC", nameof(completedAt));
        if (completionTime > DateTime.UtcNow)
            throw new ArgumentException("CompletedAt cannot be in the future", nameof(completedAt));

        return new WorkoutLogEntry
        {
            UserId = userId,
            WorkoutId = workoutId,
            PlanEnrollmentId = planEnrollmentId,
            OperationId = operationId,
            ScheduledDate = scheduledDate,
            CompletedAt = completionTime,
            Notes = notes,
            Status = WorkoutStatus.Completed,
            MissedReason = null,
            LoggedSets = loggedSets.AsReadOnly()
        };
    }

    public static WorkoutLogEntry CreateMissed(
        Guid userId,
        Guid workoutId,
        Guid planEnrollmentId,
        Guid operationId,
        DateOnly scheduledDate,
        string? missedReason = null,
        string? notes = null)
    {
        if (operationId == Guid.Empty)
            throw new ArgumentException("OperationId is required", nameof(operationId));
        if (scheduledDate == default)
            throw new ArgumentException("ScheduledDate is required", nameof(scheduledDate));

        return new WorkoutLogEntry
        {
            UserId = userId,
            WorkoutId = workoutId,
            PlanEnrollmentId = planEnrollmentId,
            OperationId = operationId,
            ScheduledDate = scheduledDate,
            CompletedAt = DateTime.UtcNow,
            Notes = notes,
            Status = WorkoutStatus.Missed,
            MissedReason = missedReason,
            LoggedSets = new List<WorkoutLogSetEntry>()
        };
    }

    public static WorkoutLogEntry Reconstitute(
        Guid id,
        Guid userId,
        Guid workoutId,
        Guid planEnrollmentId,
        DateOnly? scheduledDate,
        DateTime completedAt,
        string? notes,
        WorkoutStatus status,
        string? missedReason)
    {
        return new WorkoutLogEntry
        {
            Id = id,
            UserId = userId,
            WorkoutId = workoutId,
            PlanEnrollmentId = planEnrollmentId,
            ScheduledDate = scheduledDate,
            CompletedAt = completedAt,
            Notes = notes,
            Status = status,
            MissedReason = missedReason
        };
    }
}
