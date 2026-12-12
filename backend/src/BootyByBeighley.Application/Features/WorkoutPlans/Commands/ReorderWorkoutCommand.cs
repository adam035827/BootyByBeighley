using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.WorkoutPlans.Commands;

public record ReorderWorkoutCommand(Guid PlanId, Guid WorkoutId, int Direction) : ICommand<bool>;

public sealed class ReorderWorkoutCommandHandler(IWorkoutPlanRepository planRepository)
    : ICommandHandler<ReorderWorkoutCommand, bool>
{
    public async Task<bool> ExecuteAsync(ReorderWorkoutCommand command, CancellationToken ct)
    {
        if (command.Direction is not (-1 or 1))
            throw new ArgumentOutOfRangeException(nameof(command.Direction), "Direction must be -1 or 1.");

        var plan = await planRepository.GetByIdWithWorkoutsAsync(command.PlanId, ct)
            ?? throw new WorkoutPlanNotFoundException(command.PlanId);
        plan.MoveWorkout(command.WorkoutId, command.Direction);
        await planRepository.UpdateAsync(plan, ct);
        return true;
    }
}

public record ReorderWorkoutMovementCommand(
    Guid PlanId,
    Guid WorkoutId,
    Guid WorkoutMovementId,
    int Direction
) : ICommand<bool>;

public sealed class ReorderWorkoutMovementCommandHandler(IWorkoutPlanRepository planRepository)
    : ICommandHandler<ReorderWorkoutMovementCommand, bool>
{
    public async Task<bool> ExecuteAsync(ReorderWorkoutMovementCommand command, CancellationToken ct)
    {
        if (command.Direction is not (-1 or 1))
            throw new ArgumentOutOfRangeException(nameof(command.Direction), "Direction must be -1 or 1.");

        var plan = await planRepository.GetByIdWithWorkoutsAsync(command.PlanId, ct)
            ?? throw new WorkoutPlanNotFoundException(command.PlanId);
        if (plan.IsPublished)
            throw new InvalidOperationException("Published plans cannot be modified.");

        var workout = plan.Workouts.SingleOrDefault(item => item.Id == command.WorkoutId)
            ?? throw new WorkoutNotFoundException(command.WorkoutId);
        workout.MoveMovement(command.WorkoutMovementId, command.Direction);
        await planRepository.UpdateAsync(plan, ct);
        return true;
    }
}
