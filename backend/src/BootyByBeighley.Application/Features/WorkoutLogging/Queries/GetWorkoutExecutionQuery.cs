using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;

namespace BootyByBeighley.Application.Features.WorkoutLogging.Queries;

public record GetWorkoutExecutionQuery(
    Guid StudentId,
    Guid PlanEnrollmentId,
    Guid WorkoutId
) : IQuery<WorkoutExecutionDto?>;

public sealed class GetWorkoutExecutionQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IMovementRepository movementRepository,
    IWorkoutLogRepository logRepository)
    : IQueryHandler<GetWorkoutExecutionQuery, WorkoutExecutionDto?>
{
    public async Task<WorkoutExecutionDto?> ExecuteAsync(
        GetWorkoutExecutionQuery query,
        CancellationToken ct)
    {
        var enrollment = await enrollmentRepository.GetByIdAsync(query.PlanEnrollmentId, ct);
        if (enrollment is null || enrollment.UserId != query.StudentId ||
            enrollment.Status != PlanEnrollmentStatus.Active)
            return null;

        var plan = await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct);
        if (plan is null || !plan.IsPublished)
            return null;

        var workout = plan.Workouts.SingleOrDefault(candidate => candidate.Id == query.WorkoutId);
        if (workout is null)
            return null;

        var previousLog = (await logRepository.GetByStudentIdAsync(query.StudentId, ct))
            .Where(log => log.WorkoutId == query.WorkoutId &&
                log.PlanEnrollmentId == query.PlanEnrollmentId &&
                log.Status == Domain.WorkoutStatus.Completed)
            .OrderByDescending(log => log.CompletedAt)
            .FirstOrDefault();

        var movements = new List<WorkoutExecutionMovementDto>();
        foreach (var prescription in workout.Movements.OrderBy(movement => movement.Order))
        {
            var movement = await movementRepository.GetByIdAsync(prescription.MovementId, ct);
            if (movement is null)
                throw new InvalidOperationException("A movement assigned to this workout was not found.");

            var previousSets = previousLog?.LoggedSets
                .Where(set => set.WorkoutMovementId == prescription.Id)
                .OrderBy(set => set.SetNumber)
                .Select(set => new PreviousSetPerformanceDto(
                    set.SetNumber,
                    set.RepsCompleted,
                    set.WeightUsed,
                    set.DurationSeconds))
                .ToList() ?? [];

            movements.Add(new WorkoutExecutionMovementDto(
                prescription.Id,
                movement.Id,
                movement.Name,
                movement.Description,
                movement.VideoUrl,
                movement.VideoCaption,
                prescription.Order,
                prescription.PrescribedSets,
                prescription.PrescribedReps,
                prescription.PrescribedRestSeconds,
                previousSets));
        }

        return new WorkoutExecutionDto(
            workout.Id,
            enrollment.Id,
            workout.Name,
            workout.Description,
            workout.EstimatedDurationMinutes,
            previousLog?.CompletedAt,
            movements);
    }
}

public record WorkoutExecutionDto(
    Guid WorkoutId,
    Guid PlanEnrollmentId,
    string Name,
    string? Description,
    int EstimatedDurationMinutes,
    DateTime? PreviouslyCompletedAt,
    List<WorkoutExecutionMovementDto> Movements);

public record WorkoutExecutionMovementDto(
    Guid WorkoutMovementId,
    Guid MovementId,
    string Name,
    string? Description,
    string? VideoUrl,
    string? VideoCaption,
    int Order,
    int PrescribedSets,
    int PrescribedReps,
    int? PrescribedRestSeconds,
    List<PreviousSetPerformanceDto> PreviousSets);

public record PreviousSetPerformanceDto(
    int SetNumber,
    int RepsCompleted,
    decimal? WeightUsed,
    int? DurationSeconds);
