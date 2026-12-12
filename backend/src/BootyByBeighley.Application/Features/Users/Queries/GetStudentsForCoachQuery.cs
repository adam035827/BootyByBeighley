using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.Users.Queries;

public record GetStudentsForCoachQuery : IQuery<List<StudentRosterItemDto>>;

public sealed class GetStudentsForCoachQueryHandler(
    IUserRepository userRepository,
    IPlanEnrollmentRepository planEnrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IWorkoutLogRepository workoutLogRepository)
    : IQueryHandler<GetStudentsForCoachQuery, List<StudentRosterItemDto>>
{
    public async Task<List<StudentRosterItemDto>> ExecuteAsync(GetStudentsForCoachQuery query, CancellationToken ct)
    {
        var students = await userRepository.GetAllByRoleAsync(UserRole.Student, ct);
        var result = new List<StudentRosterItemDto>();

        foreach (var student in students)
        {
            var enrollments = await planEnrollmentRepository.GetByStudentIdAsync(student.Id, ct);
            var activeEnrollments = new List<StudentActiveEnrollmentDto>();

            foreach (var enrollment in enrollments
                .Where(item => item.Status == PlanEnrollmentStatus.Active))
            {
                var plan = await workoutPlanRepository.GetByIdAsync(enrollment.WorkoutPlanId, ct);
                if (plan is null)
                    continue;

                activeEnrollments.Add(new StudentActiveEnrollmentDto(
                    enrollment.Id,
                    plan.Id,
                    plan.Name,
                    enrollment.StartDate,
                    enrollment.PlannedEndDate,
                    enrollment.GetSelectedTrainingDays().ToList()));
            }

            var lastWorkout = await workoutLogRepository.GetLastLogForStudentAsync(student.Id, ct);

            result.Add(new StudentRosterItemDto(
                student.Id,
                student.Email,
                student.FirstName,
                student.LastName,
                activeEnrollments.Count,
                lastWorkout?.CompletedAt,
                false,
                false,
                activeEnrollments));
        }

        return result.OrderBy(s => s.FirstName).ThenBy(s => s.LastName).ToList();
    }
}

public record StudentRosterItemDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    int ActivePlanCount,
    DateTime? LastWorkoutDate,
    bool HasPendingFeedback,
    bool HasUnreadPrs,
    List<StudentActiveEnrollmentDto> ActiveEnrollments);

public record StudentActiveEnrollmentDto(
    Guid EnrollmentId,
    Guid PlanId,
    string PlanName,
    DateTime StartDate,
    DateTime EndDate,
    List<DayOfWeek> SelectedTrainingDays);
