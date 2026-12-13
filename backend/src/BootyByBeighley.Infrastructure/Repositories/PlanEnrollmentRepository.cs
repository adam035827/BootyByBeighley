using Microsoft.EntityFrameworkCore;
using Npgsql;
using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Infrastructure.Persistence;

namespace BootyByBeighley.Infrastructure.Repositories;

internal sealed class PlanEnrollmentRepository(AppDbContext context) : IPlanEnrollmentRepository
{
    public async Task AddAsync(PlanEnrollment enrollment, CancellationToken ct)
    {
        context.PlanEnrollments.Add(enrollment);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_PlanEnrollments_UserId_WorkoutPlanId"
            })
        {
            throw new InvalidOperationException(
                "An active assignment already exists for this student and plan.",
                exception);
        }
    }

    public async Task UpdateAsync(PlanEnrollment enrollment, CancellationToken ct)
    {
        context.PlanEnrollments.Update(enrollment);
        try
        {
            await context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            throw CreateConcurrencyConflict(exception);
        }
    }

    public async Task ReplaceActiveAssignmentAsync(
        PlanEnrollment existing,
        PlanEnrollment replacement,
        CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        try
        {
            context.PlanEnrollments.Update(existing);
            await context.SaveChangesAsync(ct);
            context.PlanEnrollments.Add(replacement);
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(ct);
            throw CreateConcurrencyConflict(exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_PlanEnrollments_UserId_WorkoutPlanId"
            })
        {
            await transaction.RollbackAsync(ct);
            throw new PlanEnrollmentConflictException(
                "An active assignment already exists for this student and plan.",
                exception);
        }
    }

    private static PlanEnrollmentConflictException CreateConcurrencyConflict(
        DbUpdateConcurrencyException exception)
    {
        return new PlanEnrollmentConflictException(
            "The plan enrollment changed before this assignment could be saved. Reload and try again.",
            exception);
    }

    public async Task<PlanEnrollment?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        return await context.PlanEnrollments.FirstOrDefaultAsync(e => e.Id == id, ct);
    }

    public async Task<List<PlanEnrollment>> GetByStudentIdAsync(Guid studentId, CancellationToken ct)
    {
        return await context.PlanEnrollments
            .Where(e => e.UserId == studentId)
            .ToListAsync(ct);
    }

    public async Task<PlanEnrollment?> GetActiveByStudentAndPlanAsync(Guid studentId, Guid planId, CancellationToken ct)
    {
        return await context.PlanEnrollments
            .FirstOrDefaultAsync(
                e => e.UserId == studentId &&
                     e.WorkoutPlanId == planId &&
                     e.Status == PlanEnrollmentStatus.Active,
                ct);
    }

    public Task<PlanEnrollment?> GetByProgressionOperationAsync(
        Guid studentId,
        Guid operationId,
        CancellationToken ct) => context.PlanEnrollments.FirstOrDefaultAsync(
            enrollment => enrollment.UserId == studentId &&
                enrollment.ProgressionOperationId == operationId,
            ct);

    public async Task<int> GetEnrolledCountByPlanAsync(Guid planId, CancellationToken ct)
    {
        return await context.PlanEnrollments
            .Where(e => e.WorkoutPlanId == planId && e.Status == PlanEnrollmentStatus.Active)
            .CountAsync(ct);
    }
}
