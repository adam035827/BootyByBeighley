using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Queries;

public record GetStudentPlansQuery(Guid StudentId) : IQuery<List<StudentPlanDto>>;

public sealed class GetStudentPlansQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository)
    : IQueryHandler<GetStudentPlansQuery, List<StudentPlanDto>>
{
    public async Task<List<StudentPlanDto>> ExecuteAsync(
        GetStudentPlansQuery query, CancellationToken ct)
    {
        var enrollments = await enrollmentRepository
            .GetByStudentIdAsync(query.StudentId, ct);
        var plans = new List<StudentPlanDto>();

        foreach (var enrollment in enrollments.Where(item => item.Status == PlanEnrollmentStatus.Active))
        {
            var plan = await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct);
            if (plan is null || !plan.IsPublished)
                continue;

            var trainingDays = JsonSerializer.Deserialize<List<DayOfWeek>>(enrollment.SelectedTrainingDays) ?? [];
            plans.Add(new StudentPlanDto(
                enrollment.Id,
                plan.Id,
                plan.Name,
                enrollment.StartDate,
                enrollment.PlannedEndDate,
                trainingDays,
                plan.Workouts
                    .OrderBy(workout => workout.Order)
                    .Select(workout => new StudentWorkoutSummaryDto(
                        workout.Id,
                        workout.Name,
                        workout.Description,
                        workout.EstimatedDurationMinutes,
                        workout.Order,
                        workout.Movements.Count))
                    .ToList()));
        }

        return plans;
    }
}

public record StudentPlanDto(
    Guid EnrollmentId,
    Guid PlanId,
    string Name,
    DateTime StartDate,
    DateTime PlannedEndDate,
    List<DayOfWeek> TrainingDays,
    List<StudentWorkoutSummaryDto> Workouts);

public record StudentWorkoutSummaryDto(
    Guid Id,
    string Name,
    string? Description,
    int EstimatedDurationMinutes,
    int Order,
    int MovementCount);
