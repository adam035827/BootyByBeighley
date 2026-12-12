using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.WorkoutPlans.Commands;

public record PublishWorkoutPlanCommand(Guid PlanId) : ICommand<bool>;

public sealed class PublishWorkoutPlanCommandHandler(IWorkoutPlanRepository planRepository)
    : ICommandHandler<PublishWorkoutPlanCommand, bool>
{
    public async Task<bool> ExecuteAsync(PublishWorkoutPlanCommand command, CancellationToken ct)
    {
        var plan = await planRepository.GetByIdWithWorkoutsAsync(command.PlanId, ct);
        if (plan == null)
            throw new WorkoutPlanNotFoundException(command.PlanId);

        try
        {
            plan.Publish();
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        await planRepository.UpdateAsync(plan, ct);
        return true;
    }
}
