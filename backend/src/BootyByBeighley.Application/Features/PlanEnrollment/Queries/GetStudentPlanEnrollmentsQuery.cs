using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Queries;

public record GetStudentPlanEnrollmentsQuery(Guid StudentId)
    : IQuery<List<StudentPlanEnrollmentDto>>;

public sealed class GetStudentPlanEnrollmentsQueryHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository workoutPlanRepository,
    IUserRepository userRepository)
    : IQueryHandler<GetStudentPlanEnrollmentsQuery, List<StudentPlanEnrollmentDto>>
{
    public async Task<List<StudentPlanEnrollmentDto>> ExecuteAsync(
        GetStudentPlanEnrollmentsQuery query,
        CancellationToken ct)
    {
        var student = await userRepository.GetByIdAsync(query.StudentId, ct)
            ?? throw new KeyNotFoundException("The student was not found.");
        if (student.Role != Domain.UserRole.Student)
            throw new ArgumentException("The selected user is not a student.", nameof(query.StudentId));

        var enrollments = await enrollmentRepository.GetByStudentIdAsync(query.StudentId, ct);
        var result = new List<StudentPlanEnrollmentDto>();

        foreach (var enrollment in enrollments.OrderByDescending(item => item.StartDate))
        {
            var plan = await workoutPlanRepository.GetByIdAsync(enrollment.WorkoutPlanId, ct)
                ?? throw new InvalidOperationException("An enrolled workout plan was not found.");

            result.Add(new StudentPlanEnrollmentDto(
                enrollment.Id,
                plan.Id,
                plan.Name,
                enrollment.StartDate,
                enrollment.PlannedEndDate,
                enrollment.GetSelectedTrainingDays().ToList(),
                enrollment.Status.ToString()));
        }

        return result;
    }
}

public record StudentPlanEnrollmentDto(
    Guid EnrollmentId,
    Guid PlanId,
    string PlanName,
    DateTime StartDate,
    DateTime EndDate,
    List<DayOfWeek> SelectedTrainingDays,
    string Status);
