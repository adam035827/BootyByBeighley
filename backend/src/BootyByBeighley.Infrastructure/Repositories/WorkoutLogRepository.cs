using Microsoft.EntityFrameworkCore;
using Npgsql;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PersonalRecords;
using BootyByBeighley.Domain.WorkoutLogs;
using BootyByBeighley.Infrastructure.Persistence;

namespace BootyByBeighley.Infrastructure.Repositories;

internal sealed class WorkoutLogRepository(AppDbContext context) : IWorkoutLogRepository
{
    public async Task AddAsync(WorkoutLogEntry logEntry, CancellationToken ct)
    {
        context.WorkoutLogEntries.Add(logEntry);
        await context.SaveChangesAsync(ct);
    }

    public async Task<WorkoutFeedback> SaveFeedbackAsync(
        WorkoutFeedback feedback,
        CancellationToken ct)
    {
        var existing = await context.WorkoutFeedback
            .AsNoTracking()
            .FirstOrDefaultAsync(
                candidate => candidate.WorkoutLogEntryId == feedback.WorkoutLogEntryId,
                ct);
        if (existing is not null)
            return existing;

        context.WorkoutFeedback.Add(feedback);
        try
        {
            await context.SaveChangesAsync(ct);
            return feedback;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            context.ChangeTracker.Clear();
            var winner = await context.WorkoutFeedback
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    candidate => candidate.WorkoutLogEntryId == feedback.WorkoutLogEntryId,
                    ct);

            return winner ?? throw new InvalidOperationException(
                "Feedback was not found after a concurrent submission.",
                exception);
        }
    }

    public async Task<WorkoutCompletionSaveResult> SaveCompletionAsync(
        WorkoutLogEntry logEntry,
        IReadOnlyDictionary<Guid, decimal> maxWeightByMovement,
        CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);

        if (logEntry.OperationId is Guid operationId)
        {
            var existing = await context.WorkoutLogEntries
                .Include(entry => entry.LoggedSets)
                .FirstOrDefaultAsync(
                    entry => entry.UserId == logEntry.UserId && entry.OperationId == operationId,
                    ct);

            if (existing is not null)
                return new WorkoutCompletionSaveResult(existing, false, []);
        }

        context.WorkoutLogEntries.Add(logEntry);
        var changes = new List<WorkoutLogPersonalRecordChange>();

        foreach (var (movementId, weight) in maxWeightByMovement.OrderBy(pair => pair.Key))
        {
            var lockKey = $"{logEntry.UserId:D}:{movementId:D}";
            // Lock the logical PR key before its first read so insert races cannot bypass row locking.
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))",
                ct);

            var personalRecord = await context.PersonalRecords
                .FirstOrDefaultAsync(
                    record => record.UserId == logEntry.UserId && record.MovementId == movementId,
                    ct);

            if (personalRecord is null)
            {
                context.PersonalRecords.Add(PersonalRecord.Create(logEntry.UserId, movementId, weight));
                changes.Add(new WorkoutLogPersonalRecordChange(movementId, weight));
            }
            else if (weight > personalRecord.MaxWeightKg)
            {
                personalRecord.UpdateMaxWeight(weight);
                changes.Add(new WorkoutLogPersonalRecordChange(movementId, weight));
            }
        }

        try
        {
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return new WorkoutCompletionSaveResult(logEntry, true, changes);
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(ct);
            context.ChangeTracker.Clear();

            var existing = await context.WorkoutLogEntries
                .Include(entry => entry.LoggedSets)
                .FirstOrDefaultAsync(
                    entry => entry.UserId == logEntry.UserId &&
                        ((logEntry.OperationId != null && entry.OperationId == logEntry.OperationId) ||
                         (logEntry.ScheduledDate != null &&
                          entry.PlanEnrollmentId == logEntry.PlanEnrollmentId &&
                          entry.ScheduledDate == logEntry.ScheduledDate)),
                    ct);

            if (existing is not null)
                return new WorkoutCompletionSaveResult(existing, false, []);

            throw;
        }
    }

    public async Task UpdateAsync(WorkoutLogEntry logEntry, CancellationToken ct)
    {
        context.WorkoutLogEntries.Update(logEntry);
        await context.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var logEntry = await context.WorkoutLogEntries.FindAsync(new object[] { id }, cancellationToken: ct);
        if (logEntry != null)
        {
            context.WorkoutLogEntries.Remove(logEntry);
            await context.SaveChangesAsync(ct);
        }
    }

    public async Task<WorkoutLogEntry?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Include(e => e.LoggedSets)
            .FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<WorkoutLogEntry?> GetByOperationIdAsync(
        Guid studentId,
        Guid operationId,
        CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Include(entry => entry.LoggedSets)
            .FirstOrDefaultAsync(
                entry => entry.UserId == studentId && entry.OperationId == operationId,
                ct);
    }

    public async Task<WorkoutLogEntry?> GetByScheduledOccurrenceAsync(
        Guid studentId,
        Guid planEnrollmentId,
        DateOnly scheduledDate,
        CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Include(entry => entry.LoggedSets)
            .FirstOrDefaultAsync(
                entry => entry.UserId == studentId &&
                    entry.PlanEnrollmentId == planEnrollmentId &&
                    entry.ScheduledDate == scheduledDate,
                ct);
    }

    public async Task<List<WorkoutLogEntry>> GetByStudentIdAsync(Guid studentId, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Where(e => e.UserId == studentId)
            .Include(e => e.LoggedSets)
            .ToListAsync(ct);
    }

    public async Task<List<WorkoutFeedback>> GetFeedbackByLogEntryIdsAsync(
        IReadOnlyCollection<Guid> logEntryIds,
        CancellationToken ct)
    {
        if (logEntryIds.Count == 0)
            return [];

        return await context.WorkoutFeedback
            .Where(feedback => logEntryIds.Contains(feedback.WorkoutLogEntryId))
            .ToListAsync(ct);
    }

    public async Task<int> CountCompletedByStudentAsync(Guid studentId, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .CountAsync(e => e.UserId == studentId && e.Status == WorkoutStatus.Completed, ct);
    }

    public async Task<int> CountMissedByStudentAsync(Guid studentId, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .CountAsync(e => e.UserId == studentId && e.Status == WorkoutStatus.Missed, ct);
    }

    public async Task<WorkoutLogEntry?> GetLastLogForStudentAsync(Guid studentId, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Where(e => e.UserId == studentId)
            .OrderByDescending(e => e.CompletedAt)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<List<WorkoutLogEntry>> GetRecentCompletedLogsAsync(DateTime since, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .Where(e => e.Status == WorkoutStatus.Completed && e.CompletedAt >= since)
            .Include(e => e.LoggedSets)
            .OrderByDescending(e => e.CompletedAt)
            .ToListAsync(ct);
    }

    public async Task<bool> HasLogsForEnrollmentAsync(Guid planEnrollmentId, CancellationToken ct)
    {
        return await context.WorkoutLogEntries
            .AnyAsync(entry => entry.PlanEnrollmentId == planEnrollmentId, ct);
    }
}
