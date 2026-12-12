using System.ComponentModel.DataAnnotations;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Commands;

public record EnrollStudentToPlanCommand(
    Guid StudentId,
    Guid WorkoutPlanId,
    [Required, MinLength(1)] List<DayOfWeek> SelectedTrainingDays,
    DateOnly StartDate
) : ICommand<PlanEnrollmentDto>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StudentId == Guid.Empty)
            yield return new ValidationResult("A student id is required.", [nameof(StudentId)]);
        if (WorkoutPlanId == Guid.Empty)
            yield return new ValidationResult("A workout plan id is required.", [nameof(WorkoutPlanId)]);
        if (SelectedTrainingDays?.Any(day => !Enum.IsDefined(day)) == true)
            yield return new ValidationResult("Only valid weekdays may be selected.", [nameof(SelectedTrainingDays)]);
        if (SelectedTrainingDays is not null &&
            SelectedTrainingDays.Distinct().Count() != SelectedTrainingDays.Count)
            yield return new ValidationResult("Selected training days must be distinct.", [nameof(SelectedTrainingDays)]);
        if (StartDate == default)
            yield return new ValidationResult("A start date is required.", [nameof(StartDate)]);
    }
}

public sealed class EnrollStudentToPlanCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository,
    IWorkoutPlanRepository planRepository,
    IUserRepository userRepository,
    IWorkoutLogRepository workoutLogRepository)
    : ICommandHandler<EnrollStudentToPlanCommand, PlanEnrollmentDto>
{
    public async Task<PlanEnrollmentDto> ExecuteAsync(
        EnrollStudentToPlanCommand command, CancellationToken ct)
    {
        ValidateRequest(command);

        var student = await userRepository.GetByIdAsync(command.StudentId, ct)
            ?? throw new KeyNotFoundException("The student was not found.");
        if (student.Role != UserRole.Student)
            throw new ArgumentException("The selected user is not a student.", nameof(command.StudentId));

        var plan = await planRepository.GetByIdAsync(command.WorkoutPlanId, ct)
            ?? throw new KeyNotFoundException("The workout plan was not found.");
        if (!plan.IsPublished)
            throw new InvalidOperationException("The workout plan is not published.");
        if (command.SelectedTrainingDays.Count != plan.TrainingFrequencyDaysPerWeek)
            throw new ArgumentException(
                $"The plan requires exactly {plan.TrainingFrequencyDaysPerWeek} training days.",
                nameof(command.SelectedTrainingDays));

        var startDateUtc = command.StartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var enrollment = await enrollmentRepository.GetActiveByStudentAndPlanAsync(
            command.StudentId,
            command.WorkoutPlanId,
            ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (enrollment is not null)
        {
            if (enrollment.HasSameSchedule(
                    command.SelectedTrainingDays,
                    plan.DurationWeeks,
                    startDateUtc))
                return ToDto(enrollment);

            var hasLogs = await workoutLogRepository.HasLogsForEnrollmentAsync(enrollment.Id, ct);
            if (hasLogs)
            {
                if (command.StartDate < today)
                    throw new ArgumentException(
                        "A replacement assignment must start today or later in UTC.",
                        nameof(command.StartDate));

                var replacement = Domain.PlanEnrollments.PlanEnrollment.Create(
                    command.StudentId,
                    command.WorkoutPlanId,
                    command.SelectedTrainingDays,
                    plan.DurationWeeks,
                    startDateUtc);
                enrollment.Archive();
                await enrollmentRepository.ReplaceActiveAssignmentAsync(
                    enrollment,
                    replacement,
                    ct);
                enrollment = replacement;
            }
            else
            {
                var existingStartDate = DateOnly.FromDateTime(enrollment.StartDate);
                if (command.StartDate < today && command.StartDate != existingStartDate)
                    throw new ArgumentException(
                        "A revised assignment cannot move its start date into the past.",
                        nameof(command.StartDate));

                enrollment.Revise(
                    command.SelectedTrainingDays,
                    plan.DurationWeeks,
                    startDateUtc);
                await enrollmentRepository.UpdateAsync(enrollment, ct);
            }
        }
        else
        {
            if (command.StartDate < today)
                throw new ArgumentException(
                    "A new assignment must start today or later in UTC.",
                    nameof(command.StartDate));

            enrollment = Domain.PlanEnrollments.PlanEnrollment.Create(
                command.StudentId,
                command.WorkoutPlanId,
                command.SelectedTrainingDays,
                plan.DurationWeeks,
                startDateUtc);
            await enrollmentRepository.AddAsync(enrollment, ct);
        }

        return ToDto(enrollment);
    }

    private static PlanEnrollmentDto ToDto(Domain.PlanEnrollments.PlanEnrollment enrollment)
    {
        return new PlanEnrollmentDto(
            enrollment.Id,
            enrollment.UserId,
            enrollment.WorkoutPlanId,
            enrollment.StartDate,
            enrollment.PlannedEndDate,
            enrollment.GetSelectedTrainingDays().ToList(),
            enrollment.Status.ToString());
    }

    private static void ValidateRequest(EnrollStudentToPlanCommand command)
    {
        if (command.StudentId == Guid.Empty)
            throw new ArgumentException("A student id is required.", nameof(command.StudentId));
        if (command.WorkoutPlanId == Guid.Empty)
            throw new ArgumentException("A workout plan id is required.", nameof(command.WorkoutPlanId));
        if (command.SelectedTrainingDays is null || command.SelectedTrainingDays.Count == 0)
            throw new ArgumentException("At least one training day is required.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Any(day => !Enum.IsDefined(day)))
            throw new ArgumentException("Only valid weekdays may be selected.", nameof(command.SelectedTrainingDays));
        if (command.SelectedTrainingDays.Distinct().Count() != command.SelectedTrainingDays.Count)
            throw new ArgumentException("Selected training days must be distinct.", nameof(command.SelectedTrainingDays));
        if (command.StartDate == default)
            throw new ArgumentException("A start date is required.", nameof(command.StartDate));
    }
}

public record PlanEnrollmentDto(
    Guid Id,
    Guid StudentId,
    Guid PlanId,
    DateTime StartDate,
    DateTime EndDate,
    List<DayOfWeek> SelectedTrainingDays,
    string Status);
