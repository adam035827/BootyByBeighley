using BootyByBeighley.Application.Common.Exceptions;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BootyByBeighley.Infrastructure.Repositories;

internal sealed class OnboardingRepository(AppDbContext context) : IOnboardingRepository
{
    public Task<OnboardingSubmission?> GetByIdAsync(Guid id, CancellationToken ct) =>
        context.OnboardingSubmissions.FirstOrDefaultAsync(submission => submission.Id == id, ct);

    public Task<OnboardingSubmission?> GetByOperationIdAsync(
        Guid userId,
        Guid operationId,
        CancellationToken ct) =>
        context.OnboardingSubmissions.FirstOrDefaultAsync(
            submission => submission.UserId == userId && submission.OperationId == operationId,
            ct);

    public Task<OnboardingSubmission?> GetLatestAsync(Guid userId, CancellationToken ct) =>
        context.OnboardingSubmissions
            .Where(submission => submission.UserId == userId)
            .OrderByDescending(submission => submission.SubmittedAt)
            .FirstOrDefaultAsync(ct);

    public Task<OnboardingSubmission?> GetLatestMatchedAsync(Guid userId, CancellationToken ct) =>
        context.OnboardingSubmissions
            .Where(submission => submission.UserId == userId &&
                submission.Status == OnboardingSubmissionStatus.Matched &&
                submission.EnrollmentId.HasValue)
            .OrderByDescending(submission => submission.SubmittedAt)
            .FirstOrDefaultAsync(ct);

    public Task<List<Guid>> GetResponseIdsAsync(Guid submissionId, CancellationToken ct) =>
        context.QuestionnaireResponses
            .Where(response => response.SubmissionId == submissionId)
            .OrderBy(response => response.Id)
            .Select(response => response.Id)
            .ToListAsync(ct);

    public Task<List<OnboardingSubmission>> GetPendingCoachReviewsAsync(CancellationToken ct) =>
        context.OnboardingSubmissions
            .Where(submission => submission.Status == OnboardingSubmissionStatus.CoachReview ||
                submission.Status == OnboardingSubmissionStatus.PhaseCoachApproval)
            .OrderBy(submission => submission.SubmittedAt)
            .ToListAsync(ct);

    public Task SaveSubmissionAsync(
        OnboardingSubmission submission,
        IReadOnlyList<QuestionnaireResponse> responses,
        PlanEnrollment? enrollmentToAdd,
        PlanEnrollment? enrollmentToRevise,
        PlanEnrollment? enrollmentToArchive,
        PlanEnrollment? replacementEnrollment,
        CancellationToken ct) => SaveAsync(
            submission,
            responses,
            enrollmentToAdd,
            enrollmentToRevise,
            enrollmentToArchive,
            replacementEnrollment,
            addSubmission: true,
            ct);

    public Task ResolveCoachReviewAsync(
        OnboardingSubmission submission,
        PlanEnrollment? enrollmentToAdd,
        PlanEnrollment? enrollmentToRevise,
        PlanEnrollment? enrollmentToArchive,
        PlanEnrollment? replacementEnrollment,
        CancellationToken ct) => SaveAsync(
            submission,
            [],
            enrollmentToAdd,
            enrollmentToRevise,
            enrollmentToArchive,
            replacementEnrollment,
            addSubmission: false,
            ct);

    private async Task SaveAsync(
        OnboardingSubmission submission,
        IReadOnlyList<QuestionnaireResponse> responses,
        PlanEnrollment? enrollmentToAdd,
        PlanEnrollment? enrollmentToRevise,
        PlanEnrollment? enrollmentToArchive,
        PlanEnrollment? replacementEnrollment,
        bool addSubmission,
        CancellationToken ct)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(ct);
        if (addSubmission)
            context.OnboardingSubmissions.Add(submission);
        else
            context.OnboardingSubmissions.Update(submission);
        context.QuestionnaireResponses.AddRange(responses);
        if (enrollmentToAdd is not null)
            context.PlanEnrollments.Add(enrollmentToAdd);
        if (enrollmentToRevise is not null)
            context.PlanEnrollments.Update(enrollmentToRevise);
        if (enrollmentToArchive is not null)
            context.PlanEnrollments.Update(enrollmentToArchive);
        if (replacementEnrollment is not null)
            context.PlanEnrollments.Add(replacementEnrollment);

        try
        {
            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            await transaction.RollbackAsync(ct);
            throw new PlanEnrollmentConflictException(
                "The plan enrollment changed before onboarding could be saved. Reload and try again.",
                exception);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "IX_OnboardingSubmissions_UserId_OperationId"
            })
        {
            await transaction.RollbackAsync(ct);
            throw new InvalidOperationException(
                "This onboarding operation has already been submitted.",
                exception);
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
}
