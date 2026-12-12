using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.WorkoutPlans.Commands;

public record AddMovementToWorkoutCommand(
    Guid PlanId,
    Guid WorkoutId,
    Guid MovementId,
    [Range(1, 20)] int PrescribedSets,
    [Range(1, 100)] int PrescribedReps,
    [Range(0, 300)] int? PrescribedRestSeconds
) : ICommand<WorkoutMovementDto>;

public sealed class AddMovementToWorkoutCommandHandler(
    IWorkoutPlanRepository planRepository,
    IMovementRepository movementRepository)
    : ICommandHandler<AddMovementToWorkoutCommand, WorkoutMovementDto>
{
    public async Task<WorkoutMovementDto> ExecuteAsync(AddMovementToWorkoutCommand command, CancellationToken ct)
    {
        var plan = await planRepository.GetByIdWithWorkoutsAsync(command.PlanId, ct)
            ?? throw new WorkoutPlanNotFoundException(command.PlanId);
        if (plan.IsPublished)
            throw new InvalidOperationException("Published plans cannot be modified.");

        var workout = plan.Workouts.SingleOrDefault(item => item.Id == command.WorkoutId)
            ?? throw new WorkoutNotFoundException(command.WorkoutId);
        var movement = await movementRepository.GetByIdAsync(command.MovementId, ct)
            ?? throw new MovementNotFoundException(command.MovementId);

        workout.AddMovement(
            movement.Id,
            command.PrescribedSets,
            command.PrescribedReps,
            command.PrescribedRestSeconds);

        await planRepository.UpdateAsync(plan, ct);
        var added = workout.Movements.OrderBy(item => item.Order).Last();
        return new WorkoutMovementDto(
            added.Id,
            movement.Id,
            movement.Name,
            added.Order,
            added.PrescribedSets,
            added.PrescribedReps,
            added.PrescribedRestSeconds);
    }
}

public record WorkoutMovementDto(
    Guid Id,
    Guid MovementId,
    string MovementName,
    int Order,
    int PrescribedSets,
    int PrescribedReps,
    int? PrescribedRestSeconds);
