using BootyByBeighley.Domain.PlanEnrollments;
using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Application.Common.Interfaces;

public interface IOnboardingRepository
{
    Task<OnboardingSubmission?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<OnboardingSubmission?> GetByOperationIdAsync(Guid userId, Guid operationId, CancellationToken ct);
    Task<OnboardingSubmission?> GetLatestAsync(Guid userId, CancellationToken ct);
    Task<OnboardingSubmission?> GetLatestMatchedAsync(Guid userId, CancellationToken ct);
    Task<List<Guid>> GetResponseIdsAsync(Guid submissionId, CancellationToken ct);
    Task<List<OnboardingSubmission>> GetPendingCoachReviewsAsync(CancellationToken ct);
    Task SaveSubmissionAsync(
        OnboardingSubmission submission,
        IReadOnlyList<QuestionnaireResponse> responses,
        PlanEnrollment? enrollmentToAdd,
        PlanEnrollment? enrollmentToRevise,
        PlanEnrollment? enrollmentToArchive,
        PlanEnrollment? replacementEnrollment,
        CancellationToken ct);
    Task ResolveCoachReviewAsync(
        OnboardingSubmission submission,
        PlanEnrollment? enrollmentToAdd,
        PlanEnrollment? enrollmentToRevise,
        PlanEnrollment? enrollmentToArchive,
        PlanEnrollment? replacementEnrollment,
        CancellationToken ct);
}
