using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;

namespace BootyByBeighley.Application.Features.WorkoutScheduling.Queries;

public record GetStudentScheduleQuery(Guid StudentId, DateOnly LocalDate)
    : IQuery<StudentScheduleDto>;

public sealed class GetStudentScheduleQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IWorkoutLogRepository logRepository)
    : IQueryHandler<GetStudentScheduleQuery, StudentScheduleDto>
{
    public async Task<StudentScheduleDto> ExecuteAsync(
        GetStudentScheduleQuery query,
        CancellationToken ct)
    {
        var enrollments = (await enrollmentRepository.GetByStudentIdAsync(query.StudentId, ct))
            .Where(enrollment =>
                enrollment.Status == PlanEnrollmentStatus.Active &&
                DateOnly.FromDateTime(enrollment.PlannedEndDate) >= query.LocalDate)
            .ToList();
        var logs = await logRepository.GetByStudentIdAsync(query.StudentId, ct);
        var candidates = new List<ScheduledWorkoutCandidate>();

        foreach (var enrollment in enrollments)
        {
            var plan = await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct);
            if (plan is null || !plan.IsPublished)
                continue;

            var orderedWorkouts = plan.Workouts.OrderBy(workout => workout.Order).ToList();
            if (orderedWorkouts.Count == 0)
                continue;

            var todayIndex = enrollment.GetScheduledWorkoutIndex(query.LocalDate, orderedWorkouts.Count);
            var nextTrainingDate = todayIndex is not null
                ? query.LocalDate
                : enrollment.GetNextTrainingDate(query.LocalDate.AddDays(1));
            if (nextTrainingDate is null)
                continue;

            var scheduledDate = nextTrainingDate.Value;
            var workoutIndex = todayIndex ?? enrollment.GetScheduledWorkoutIndex(
                scheduledDate,
                orderedWorkouts.Count)!.Value;
            var workout = orderedWorkouts[workoutIndex];
            var log = logs.FirstOrDefault(entry =>
                entry.PlanEnrollmentId == enrollment.Id &&
                entry.ScheduledDate == scheduledDate);

            candidates.Add(new ScheduledWorkoutCandidate(
                scheduledDate == query.LocalDate,
                new ScheduledWorkoutDto(
                    enrollment.Id,
                    plan.Id,
                    workout.Id,
                    scheduledDate,
                    plan.Name,
                    workout.Name,
                    workout.EstimatedDurationMinutes,
                    workout.Movements.Count,
                    log?.Status.ToString())));
        }

        var todayWorkouts = candidates
            .Where(candidate => candidate.IsToday)
            .Select(candidate => candidate.Workout)
            .OrderBy(workout => workout.PlanName)
            .ToList();
        var workouts = todayWorkouts;
        if (workouts.Count == 0)
        {
            var nextDate = candidates
                .Select(candidate => candidate.Workout.ScheduledDate)
                .DefaultIfEmpty()
                .Min();
            workouts = candidates
                .Where(candidate => candidate.Workout.ScheduledDate == nextDate)
                .Select(candidate => candidate.Workout)
                .OrderBy(candidate => candidate.PlanName)
                .ToList();
        }

        return new StudentScheduleDto(
            query.LocalDate,
            todayWorkouts.Count > 0,
            workouts);
    }

    private sealed record ScheduledWorkoutCandidate(bool IsToday, ScheduledWorkoutDto Workout);
}

public record StudentScheduleDto(
    DateOnly LocalDate,
    bool HasWorkoutToday,
    List<ScheduledWorkoutDto> Workouts);

public record ScheduledWorkoutDto(
    Guid PlanEnrollmentId,
    Guid PlanId,
    Guid WorkoutId,
    DateOnly ScheduledDate,
    string PlanName,
    string WorkoutName,
    int EstimatedDurationMinutes,
    int MovementCount,
    string? Status);
