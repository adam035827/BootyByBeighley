using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.WorkoutPlans;

namespace BootyByBeighley.Application.Features.WorkoutPlans.Commands;

public record AddWorkoutToPlanCommand(
    Guid PlanId,
    [Required][StringLength(255, MinimumLength = 1)] string Name,
    string? Description,
    [Range(1, 600)] int EstimatedDurationMinutes
) : ICommand<WorkoutDto>;

public sealed class AddWorkoutToPlanCommandHandler(IWorkoutPlanRepository planRepository)
    : ICommandHandler<AddWorkoutToPlanCommand, WorkoutDto>
{
    public async Task<WorkoutDto> ExecuteAsync(AddWorkoutToPlanCommand command, CancellationToken ct)
    {
        var plan = await planRepository.GetByIdWithWorkoutsAsync(command.PlanId, ct)
            ?? throw new WorkoutPlanNotFoundException(command.PlanId);

        var workout = plan.AddWorkout(
            command.Name.Trim(),
            command.EstimatedDurationMinutes,
            command.Description?.Trim());

        await planRepository.UpdateAsync(plan, ct);
        return workout.ToDto();
    }
}

public record WorkoutDto(
    Guid Id,
    string Name,
    string? Description,
    int EstimatedDurationMinutes,
    int Order);

internal static class WorkoutMappings
{
    public static WorkoutDto ToDto(this Workout workout)
    {
        return new WorkoutDto(
            workout.Id,
            workout.Name,
            workout.Description,
            workout.EstimatedDurationMinutes,
            workout.Order);
    }
}
