using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.WorkoutPlans;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Queries;

public record GetWorkoutHistoryQuery(Guid StudentId) : IQuery<List<WorkoutHistoryEntryDto>>;

public sealed class GetWorkoutHistoryQueryHandler(
    IWorkoutLogRepository logRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IMovementRepository movementRepository)
    : IQueryHandler<GetWorkoutHistoryQuery, List<WorkoutHistoryEntryDto>>
{
    public async Task<List<WorkoutHistoryEntryDto>> ExecuteAsync(
        GetWorkoutHistoryQuery query,
        CancellationToken ct)
    {
        var logs = (await logRepository.GetByStudentIdAsync(query.StudentId, ct))
            .OrderByDescending(log => log.ScheduledDate ?? DateOnly.FromDateTime(log.CompletedAt))
            .ThenByDescending(log => log.CompletedAt)
            .ToList();
        if (logs.Count == 0)
            return [];

        var feedbackByLogId = (await logRepository.GetFeedbackByLogEntryIdsAsync(
                logs.Select(log => log.Id).ToList(),
                ct))
            .ToDictionary(feedback => feedback.WorkoutLogEntryId);
        var planCache = new Dictionary<Guid, PlanHistoryContext>();
        var movementNames = new Dictionary<Guid, string>();
        var history = new List<WorkoutHistoryEntryDto>();

        foreach (var log in logs)
        {
            if (!planCache.TryGetValue(log.PlanEnrollmentId, out var context))
            {
                var enrollment = await enrollmentRepository.GetByIdAsync(log.PlanEnrollmentId, ct);
                var plan = enrollment is null
                    ? null
                    : await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct);
                context = new PlanHistoryContext(enrollment, plan);
                planCache[log.PlanEnrollmentId] = context;
            }

            var workout = context.Plan?.Workouts.FirstOrDefault(candidate => candidate.Id == log.WorkoutId);
            if (context.Enrollment is null || context.Enrollment.UserId != query.StudentId ||
                context.Plan is null || workout is null)
                continue;

            var results = new List<WorkoutHistoryMovementDto>();
            foreach (var loggedSet in log.LoggedSets.OrderBy(set => set.WorkoutMovementId).ThenBy(set => set.SetNumber))
            {
                var prescription = workout.Movements.FirstOrDefault(
                    movement => movement.Id == loggedSet.WorkoutMovementId);
                if (prescription is null)
                    continue;

                if (!movementNames.TryGetValue(prescription.MovementId, out var movementName))
                {
                    var movement = await movementRepository.GetByIdAsync(prescription.MovementId, ct);
                    movementName = movement?.Name ?? "Movement";
                    movementNames[prescription.MovementId] = movementName;
                }

                results.Add(new WorkoutHistoryMovementDto(
                    movementName,
                    loggedSet.SetNumber,
                    loggedSet.RepsCompleted,
                    loggedSet.WeightUsed,
                    loggedSet.DurationSeconds));
            }

            feedbackByLogId.TryGetValue(log.Id, out var feedback);
            history.Add(new WorkoutHistoryEntryDto(
                log.Id,
                log.ScheduledDate ?? DateOnly.FromDateTime(log.CompletedAt),
                log.CompletedAt,
                workout.Name,
                context.Plan.Name,
                log.Status.ToString(),
                workout.EstimatedDurationMinutes,
                log.MissedReason,
                log.Notes,
                feedback is null
                    ? null
                    : new WorkoutHistoryFeedbackDto(feedback.DifficultyRating, feedback.Comment),
                results));
        }

        return history;
    }

    private sealed record PlanHistoryContext(Domain.PlanEnrollments.PlanEnrollment? Enrollment, WorkoutPlan? Plan);
}

public record WorkoutHistoryEntryDto(
    Guid Id,
    DateOnly Date,
    DateTime LoggedAt,
    string WorkoutName,
    string PlanName,
    string Status,
    int EstimatedDurationMinutes,
    string? MissedReason,
    string? Notes,
    WorkoutHistoryFeedbackDto? Feedback,
    List<WorkoutHistoryMovementDto> Movements);

public record WorkoutHistoryMovementDto(
    string MovementName,
    int SetNumber,
    int RepsCompleted,
    decimal? WeightUsed,
    int? DurationSeconds);

public record WorkoutHistoryFeedbackDto(int DifficultyRating, string? Comment);
