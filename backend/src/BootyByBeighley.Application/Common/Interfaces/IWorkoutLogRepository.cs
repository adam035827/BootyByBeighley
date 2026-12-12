using BootyByBeighley.Domain.WorkoutLogs;

namespace BootyByBeighley.Application.Common.Interfaces;

public record WorkoutCompletionSaveResult(
    WorkoutLogEntry LogEntry,
    bool Created,
    List<WorkoutLogPersonalRecordChange> PersonalRecordChanges);

public record WorkoutLogPersonalRecordChange(Guid MovementId, decimal Weight);

public interface IWorkoutLogRepository
{
    Task AddAsync(WorkoutLogEntry logEntry, CancellationToken ct);
    Task UpdateAsync(WorkoutLogEntry logEntry, CancellationToken ct);
    Task<WorkoutFeedback> SaveFeedbackAsync(WorkoutFeedback feedback, CancellationToken ct);
    Task<WorkoutCompletionSaveResult> SaveCompletionAsync(
        WorkoutLogEntry logEntry,
        IReadOnlyDictionary<Guid, decimal> maxWeightByMovement,
        CancellationToken ct);
    Task DeleteAsync(Guid id, CancellationToken ct);
    Task<WorkoutLogEntry?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<WorkoutLogEntry?> GetByOperationIdAsync(Guid studentId, Guid operationId, CancellationToken ct);
    Task<WorkoutLogEntry?> GetByScheduledOccurrenceAsync(
        Guid studentId,
        Guid planEnrollmentId,
        DateOnly scheduledDate,
        CancellationToken ct);
    Task<List<WorkoutLogEntry>> GetByStudentIdAsync(Guid studentId, CancellationToken ct);
    Task<List<WorkoutFeedback>> GetFeedbackByLogEntryIdsAsync(
        IReadOnlyCollection<Guid> logEntryIds,
        CancellationToken ct);
    Task<int> CountCompletedByStudentAsync(Guid studentId, CancellationToken ct);
    Task<int> CountMissedByStudentAsync(Guid studentId, CancellationToken ct);
    Task<WorkoutLogEntry?> GetLastLogForStudentAsync(Guid studentId, CancellationToken ct);
    Task<List<WorkoutLogEntry>> GetRecentCompletedLogsAsync(DateTime since, CancellationToken ct);
    Task<bool> HasLogsForEnrollmentAsync(Guid planEnrollmentId, CancellationToken ct);
}
