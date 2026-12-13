using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Queries;

public record GetStudentProgressQuery(Guid StudentId) : IQuery<StudentProgressDto>;

public sealed class GetStudentProgressQueryHandler(
    IWorkoutLogRepository logRepository,
    IPersonalRecordRepository prRepository,
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IMovementRepository movementRepository)
    : IQueryHandler<GetStudentProgressQuery, StudentProgressDto>
{
    public async Task<StudentProgressDto> ExecuteAsync(
        GetStudentProgressQuery query, CancellationToken ct)
    {
        var completedCount = await logRepository.CountCompletedByStudentAsync(query.StudentId, ct);
        var missedCount = await logRepository.CountMissedByStudentAsync(query.StudentId, ct);
        var personalRecords = await prRepository.GetByStudentAsync(query.StudentId, ct);
        var logs = await logRepository.GetByStudentIdAsync(query.StudentId, ct);
        var movementNames = new Dictionary<Guid, string>();
        var historyByMovement = new Dictionary<Guid, List<PersonalRecordHistoryDto>>();
        var planCache = new Dictionary<Guid, Domain.WorkoutPlans.WorkoutPlan?>();

        foreach (var log in logs.Where(log => log.Status == WorkoutStatus.Completed))
        {
            if (!planCache.TryGetValue(log.PlanEnrollmentId, out var plan))
            {
                var enrollment = await enrollmentRepository.GetByIdAsync(log.PlanEnrollmentId, ct);
                plan = enrollment is not null && enrollment.UserId == query.StudentId
                    ? await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct)
                    : null;
                planCache[log.PlanEnrollmentId] = plan;
            }

            var workout = plan?.Workouts.FirstOrDefault(item => item.Id == log.WorkoutId);
            if (workout is null)
                continue;

            foreach (var setGroup in log.LoggedSets
                .Where(set => set.WeightUsed is > 0)
                .GroupBy(set => set.WorkoutMovementId))
            {
                var prescription = workout.Movements.FirstOrDefault(item => item.Id == setGroup.Key);
                if (prescription is null)
                    continue;

                var movementId = prescription.MovementId;
                if (!movementNames.ContainsKey(movementId))
                {
                    var movement = await movementRepository.GetByIdAsync(movementId, ct);
                    movementNames[movementId] = movement?.Name ?? "Movement";
                }

                var date = log.ScheduledDate ?? DateOnly.FromDateTime(log.CompletedAt);
                historyByMovement.TryAdd(movementId, []);
                historyByMovement[movementId].Add(new PersonalRecordHistoryDto(
                    date,
                    setGroup.Max(set => set.WeightUsed!.Value),
                    setGroup.Max(set => set.RepsCompleted)));
            }
        }

        foreach (var movementId in personalRecords
            .Select(record => record.MovementId)
            .Where(movementId => !movementNames.ContainsKey(movementId)))
        {
            var movement = await movementRepository.GetByIdAsync(movementId, ct);
            movementNames[movementId] = movement?.Name ?? "Movement";
        }

        var movements = personalRecords
            .OrderByDescending(record => record.LoggedAt)
            .Select(record => new MovementProgressDto(
                record.MovementId,
                movementNames[record.MovementId],
                record.MaxWeightKg,
                record.LoggedAt,
                historyByMovement.TryGetValue(record.MovementId, out var history)
                    ? history
                        .GroupBy(entry => entry.Date)
                        .Select(group => new PersonalRecordHistoryDto(
                            group.Key,
                            group.Max(entry => entry.MaxWeightKg),
                            group.Max(entry => entry.BestReps)))
                        .OrderBy(entry => entry.Date)
                        .ToList()
                    : []))
            .ToList();

        return new StudentProgressDto(
            completedCount,
            missedCount,
            personalRecords.Count,
            movements);
    }
}

public record StudentProgressDto(
    int WorkoutsCompleted,
    int WorkoutsMissed,
    int PersonalRecords,
    List<MovementProgressDto> Movements);

public record MovementProgressDto(
    Guid MovementId,
    string MovementName,
    decimal MaxWeightKg,
    DateTime AchievedAt,
    List<PersonalRecordHistoryDto> History);

public record PersonalRecordHistoryDto(
    DateOnly Date,
    decimal MaxWeightKg,
    int BestReps);
