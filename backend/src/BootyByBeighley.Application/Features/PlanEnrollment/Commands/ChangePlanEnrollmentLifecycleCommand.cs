using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.PlanEnrollment.Commands;

public record PausePlanEnrollmentCommand(Guid PlanEnrollmentId)
    : ICommand<PlanEnrollmentLifecycleDto>;

public sealed class PausePlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository)
    : ICommandHandler<PausePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>
{
    public async Task<PlanEnrollmentLifecycleDto> ExecuteAsync(
        PausePlanEnrollmentCommand command,
        CancellationToken ct)
    {
        var enrollment = await PlanEnrollmentCommandHelpers.GetEnrollmentAsync(
            command.PlanEnrollmentId,
            enrollmentRepository,
            ct);
        enrollment.Pause();
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return PlanEnrollmentCommandHelpers.ToDto(enrollment);
    }
}

public record ResumePlanEnrollmentCommand(Guid PlanEnrollmentId)
    : ICommand<PlanEnrollmentLifecycleDto>;

public sealed class ResumePlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository)
    : ICommandHandler<ResumePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>
{
    public async Task<PlanEnrollmentLifecycleDto> ExecuteAsync(
        ResumePlanEnrollmentCommand command,
        CancellationToken ct)
    {
        var enrollment = await PlanEnrollmentCommandHelpers.GetEnrollmentAsync(
            command.PlanEnrollmentId,
            enrollmentRepository,
            ct);
        enrollment.Resume();
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return PlanEnrollmentCommandHelpers.ToDto(enrollment);
    }
}

public record CompletePlanEnrollmentCommand(Guid PlanEnrollmentId)
    : ICommand<PlanEnrollmentLifecycleDto>;

public sealed class CompletePlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository)
    : ICommandHandler<CompletePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>
{
    public async Task<PlanEnrollmentLifecycleDto> ExecuteAsync(
        CompletePlanEnrollmentCommand command,
        CancellationToken ct)
    {
        var enrollment = await PlanEnrollmentCommandHelpers.GetEnrollmentAsync(
            command.PlanEnrollmentId,
            enrollmentRepository,
            ct);
        enrollment.Complete();
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return PlanEnrollmentCommandHelpers.ToDto(enrollment);
    }
}

public record ArchivePlanEnrollmentCommand(Guid PlanEnrollmentId)
    : ICommand<PlanEnrollmentLifecycleDto>;

public sealed class ArchivePlanEnrollmentCommandHandler(
    IPlanEnrollmentRepository enrollmentRepository)
    : ICommandHandler<ArchivePlanEnrollmentCommand, PlanEnrollmentLifecycleDto>
{
    public async Task<PlanEnrollmentLifecycleDto> ExecuteAsync(
        ArchivePlanEnrollmentCommand command,
        CancellationToken ct)
    {
        var enrollment = await PlanEnrollmentCommandHelpers.GetEnrollmentAsync(
            command.PlanEnrollmentId,
            enrollmentRepository,
            ct);
        enrollment.Archive();
        await enrollmentRepository.UpdateAsync(enrollment, ct);
        return PlanEnrollmentCommandHelpers.ToDto(enrollment);
    }
}

public record PlanEnrollmentLifecycleDto(
    Guid Id,
    Guid StudentId,
    Guid PlanId,
    string Status,
    DateTime? CompletedAt);

file sealed class PlanEnrollmentCommandHelpers
{
    public static async Task<Domain.PlanEnrollments.PlanEnrollment> GetEnrollmentAsync(
        Guid id,
        IPlanEnrollmentRepository enrollmentRepository,
        CancellationToken ct)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A plan enrollment id is required.", nameof(id));

        return await enrollmentRepository.GetByIdAsync(id, ct)
            ?? throw new KeyNotFoundException("The plan enrollment was not found.");
    }

    public static PlanEnrollmentLifecycleDto ToDto(
        Domain.PlanEnrollments.PlanEnrollment enrollment)
    {
        return new PlanEnrollmentLifecycleDto(
            enrollment.Id,
            enrollment.UserId,
            enrollment.WorkoutPlanId,
            enrollment.Status.ToString(),
            enrollment.CompletedAt);
    }
}
