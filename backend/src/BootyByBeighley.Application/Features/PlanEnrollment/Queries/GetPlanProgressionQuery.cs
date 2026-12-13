using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Queries;

public sealed record GetPlanProgressionQuery(Guid StudentId, DateOnly Today)
    : IQuery<List<PlanProgressionDto>>;

public sealed class GetPlanProgressionQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository)
    : IQueryHandler<GetPlanProgressionQuery, List<PlanProgressionDto>>
{
    public async Task<List<PlanProgressionDto>> ExecuteAsync(
        GetPlanProgressionQuery query,
        CancellationToken ct)
    {
        var results = new List<PlanProgressionDto>();
        var enrollments = await enrollmentRepository.GetByStudentIdAsync(query.StudentId, ct);
        var queuedSourceIds = enrollments
            .Where(item => item.Status == PlanEnrollmentStatus.Active && item.ProgressedFromEnrollmentId is not null)
            .Select(item => item.ProgressedFromEnrollmentId!.Value)
            .ToHashSet();

        foreach (var enrollment in enrollments.Where(item =>
                     item.Status == PlanEnrollmentStatus.Active && !queuedSourceIds.Contains(item.Id)))
        {
            var endDate = DateOnly.FromDateTime(enrollment.PlannedEndDate);
            var daysRemaining = endDate.DayNumber - query.Today.DayNumber;
            if (daysRemaining > 14)
                continue;

            var plan = await planRepository.GetByIdAsync(enrollment.WorkoutPlanId, ct);
            if (plan is null || !plan.IsPublished)
                continue;

            Domain.WorkoutPlans.WorkoutPlan? nextPlan = null;
            if (plan.NextPhasePlanId is Guid nextPlanId)
                nextPlan = await planRepository.GetByIdAsync(nextPlanId, ct);
            if (nextPlan is { IsPublished: false })
                nextPlan = null;

            var action = nextPlan is null
                ? PlanProgressionAction.Renew
                : PlanProgressionAction.Advance;
            var nextStartDate = daysRemaining < 0 ? query.Today : endDate.AddDays(1);
            results.Add(new PlanProgressionDto(
                enrollment.Id,
                plan.Id,
                plan.Name,
                endDate,
                Math.Max(daysRemaining, 0),
                daysRemaining <= 0,
                action.ToString(),
                nextPlan?.Id,
                nextPlan?.Name,
                nextStartDate,
                enrollment.GetSelectedTrainingDays().ToList(),
                nextPlan?.TrainingFrequencyDaysPerWeek ?? plan.TrainingFrequencyDaysPerWeek));
        }

        return results.OrderBy(item => item.EndDate).ToList();
    }
}

public enum PlanProgressionAction
{
    Renew = 1,
    Advance = 2
}

public sealed record PlanProgressionDto(
    Guid EnrollmentId,
    Guid PlanId,
    string PlanName,
    DateOnly EndDate,
    int DaysRemaining,
    bool IsExpired,
    string Action,
    Guid? NextPlanId,
    string? NextPlanName,
    DateOnly NextStartDate,
    List<DayOfWeek> SelectedTrainingDays,
    int RequiredTrainingDays);
