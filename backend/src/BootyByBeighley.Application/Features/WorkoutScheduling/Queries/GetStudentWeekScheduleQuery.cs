using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.WorkoutScheduling.Queries;

public record GetStudentWeekScheduleQuery(
    Guid StudentId,
    DateOnly FromDate,
    DateOnly ToDate) : IQuery<StudentWeekScheduleDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StudentId == Guid.Empty)
            yield return new ValidationResult("A student id is required.", [nameof(StudentId)]);
        if (FromDate == default)
            yield return new ValidationResult("A start date is required.", [nameof(FromDate)]);
        if (ToDate == default)
            yield return new ValidationResult("An end date is required.", [nameof(ToDate)]);
        if (FromDate != default && ToDate != default && ToDate < FromDate)
            yield return new ValidationResult("The end date cannot be before the start date.", [nameof(ToDate)]);
        else if (FromDate != default && ToDate != default && ToDate.DayNumber - FromDate.DayNumber + 1 > 31)
            yield return new ValidationResult("The requested schedule range cannot exceed 31 days.", [nameof(ToDate)]);
    }
}

public sealed class GetStudentWeekScheduleQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IWorkoutLogRepository logRepository)
    : IQueryHandler<GetStudentWeekScheduleQuery, StudentWeekScheduleDto>
{
    public async Task<StudentWeekScheduleDto> ExecuteAsync(
        GetStudentWeekScheduleQuery query,
        CancellationToken ct)
    {
        ValidateRequest(query);

        var enrollments = (await enrollmentRepository.GetByStudentIdAsync(query.StudentId, ct))
            .Where(enrollment =>
                enrollment.Status == PlanEnrollmentStatus.Active &&
                DateOnly.FromDateTime(enrollment.PlannedEndDate) >= query.FromDate &&
                DateOnly.FromDateTime(enrollment.StartDate) <= query.ToDate)
            .ToList();
        var logs = (await logRepository.GetByStudentIdAsync(query.StudentId, ct))
            .Where(entry => entry.ScheduledDate.HasValue)
            .ToDictionary(entry => (entry.PlanEnrollmentId, entry.ScheduledDate!.Value));
        var days = Enumerable.Range(0, query.ToDate.DayNumber - query.FromDate.DayNumber + 1)
            .Select(offset => new StudentWeekScheduleDayDto(query.FromDate.AddDays(offset), []))
            .ToList();
        var workoutsByDate = new Dictionary<DateOnly, List<StudentWeekScheduledWorkoutDto>>();

        foreach (var enrollment in enrollments)
        {
            var plan = await workoutPlanRepository.GetByIdWithWorkoutsAsync(enrollment.WorkoutPlanId, ct);
            if (plan is null || !plan.IsPublished)
                continue;

            var orderedWorkouts = plan.Workouts.OrderBy(workout => workout.Order).ToList();
            if (orderedWorkouts.Count == 0)
                continue;

            var firstDate = DateOnly.FromDateTime(enrollment.StartDate) > query.FromDate
                ? DateOnly.FromDateTime(enrollment.StartDate)
                : query.FromDate;
            var lastDate = DateOnly.FromDateTime(enrollment.PlannedEndDate) < query.ToDate
                ? DateOnly.FromDateTime(enrollment.PlannedEndDate)
                : query.ToDate;
            var trainingDays = enrollment.GetSelectedTrainingDays().ToHashSet();

            for (var date = firstDate; date <= lastDate; date = date.AddDays(1))
            {
                if (!trainingDays.Contains(date.DayOfWeek))
                    continue;

                var workoutIndex = enrollment.GetScheduledWorkoutIndex(date, orderedWorkouts.Count);
                if (workoutIndex is null)
                    continue;

                var workout = orderedWorkouts[workoutIndex.Value];
                logs.TryGetValue((enrollment.Id, date), out var log);
                if (!workoutsByDate.TryGetValue(date, out var workouts))
                {
                    workouts = [];
                    workoutsByDate[date] = workouts;
                }

                workouts.Add(new StudentWeekScheduledWorkoutDto(
                    enrollment.Id,
                    plan.Id,
                    workout.Id,
                    date,
                    plan.Name,
                    workout.Name,
                    workout.EstimatedDurationMinutes,
                    workout.Movements.Count,
                    log?.Status.ToString()));
            }
        }

        foreach (var day in days)
        {
            day.Workouts.AddRange(workoutsByDate.GetValueOrDefault(day.Date, [])
                .OrderBy(workout => workout.PlanName)
                .ThenBy(workout => workout.WorkoutName));
        }

        return new StudentWeekScheduleDto(query.FromDate, query.ToDate, days);
    }

    private static void ValidateRequest(GetStudentWeekScheduleQuery query)
    {
        if (query.StudentId == Guid.Empty)
            throw new ArgumentException("A student id is required.", nameof(query.StudentId));
        if (query.FromDate == default)
            throw new ArgumentException("A start date is required.", nameof(query.FromDate));
        if (query.ToDate == default)
            throw new ArgumentException("An end date is required.", nameof(query.ToDate));
        if (query.ToDate < query.FromDate)
            throw new ArgumentException("The end date cannot be before the start date.", nameof(query.ToDate));
        if (query.ToDate.DayNumber - query.FromDate.DayNumber + 1 > 31)
            throw new ArgumentException("The requested schedule range cannot exceed 31 days.", nameof(query.ToDate));
    }
}

public record StudentWeekScheduleDto(
    DateOnly StartDate,
    DateOnly EndDate,
    List<StudentWeekScheduleDayDto> Days);

public record StudentWeekScheduleDayDto(
    DateOnly Date,
    List<StudentWeekScheduledWorkoutDto> Workouts)
{
    public DayOfWeek DayOfWeek => Date.DayOfWeek;
}

public record StudentWeekScheduledWorkoutDto(
    Guid PlanEnrollmentId,
    Guid PlanId,
    Guid WorkoutId,
    DateOnly ScheduledDate,
    string PlanName,
    string WorkoutName,
    int EstimatedDurationMinutes,
    int MovementCount,
    string? Status);
