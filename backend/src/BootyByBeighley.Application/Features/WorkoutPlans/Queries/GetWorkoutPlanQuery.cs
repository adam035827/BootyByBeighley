using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Application.Features.Movements.Queries;

namespace BootyByBeighley.Application.Features.WorkoutPlans.Queries;

public record GetWorkoutPlanQuery(Guid PlanId) : IQuery<WorkoutPlanDetailDto?>;

public sealed class GetWorkoutPlanQueryHandler(
    IWorkoutPlanRepository planRepository,
    IMovementRepository movementRepository)
    : IQueryHandler<GetWorkoutPlanQuery, WorkoutPlanDetailDto?>
{
    public async Task<WorkoutPlanDetailDto?> ExecuteAsync(GetWorkoutPlanQuery query, CancellationToken ct)
    {
        var plan = await planRepository.GetByIdWithWorkoutsAsync(query.PlanId, ct);
        if (plan == null)
            return null;

        var movements = await movementRepository.GetAllAsync(ct);
        var movementNames = movements.ToDictionary(movement => movement.Id, movement => movement.Name);
        var workouts = plan.Workouts
            .OrderBy(workout => workout.Order)
            .Select(workout => new WorkoutSummaryDto(
                workout.Id,
                workout.Name,
                workout.Description,
                workout.EstimatedDurationMinutes,
                workout.Order,
                workout.Movements
                    .OrderBy(item => item.Order)
                    .Select(item => new WorkoutMovementSummaryDto(
                        item.Id,
                        item.MovementId,
                        movementNames.GetValueOrDefault(item.MovementId, "Unknown movement"),
                        item.Order,
                        item.PrescribedSets,
                        item.PrescribedReps,
                        item.PrescribedRestSeconds))
                    .ToList()))
            .ToList();

        return new WorkoutPlanDetailDto(
            plan.Id,
            plan.Name,
            plan.Difficulty.ToString(),
            plan.DurationWeeks,
            plan.TrainingFrequencyDaysPerWeek,
            plan.Description,
            plan.IsPublished,
            workouts);
    }
}

public record WorkoutPlanDetailDto(
    Guid Id,
    string Name,
    string Difficulty,
    int DurationWeeks,
    int TrainingFrequencyDaysPerWeek,
    string? Description,
    bool IsPublished,
    List<WorkoutSummaryDto> Workouts);

public record WorkoutSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    int EstimatedDurationMinutes,
    int Order,
    List<WorkoutMovementSummaryDto> Movements);

public record WorkoutMovementSummaryDto(
    Guid Id,
    Guid MovementId,
    string MovementName,
    int Order,
    int PrescribedSets,
    int PrescribedReps,
    int? PrescribedRestSeconds);
