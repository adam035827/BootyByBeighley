using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Application.Features.Onboarding.Queries;

public sealed record GetOnboardingStatusQuery(Guid StudentId) : IQuery<OnboardingStatusDto>;

public sealed class GetOnboardingStatusQueryHandler(
    IOnboardingRepository onboardingRepository,
    IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>> questionnaireHandler,
    IWorkoutPlanRepository workoutPlanRepository)
    : IQueryHandler<GetOnboardingStatusQuery, OnboardingStatusDto>
{
    public async Task<OnboardingStatusDto> ExecuteAsync(
        GetOnboardingStatusQuery query,
        CancellationToken ct)
    {
        var latest = await onboardingRepository.GetLatestAsync(query.StudentId, ct);
        var questions = await questionnaireHandler.ExecuteAsync(new GetActiveQuestionnaireQuery(), ct);
        var requiresCoachReview = latest?.Status is OnboardingSubmissionStatus.CoachReview or
            OnboardingSubmissionStatus.PhaseCoachApproval;
        return new OnboardingStatusDto(
            latest?.Status == OnboardingSubmissionStatus.Matched,
            latest is not null,
            latest is null,
            requiresCoachReview,
            latest?.Status == OnboardingSubmissionStatus.PhaseStudentAcceptance,
            latest?.SubmittedAt,
            latest is null ? null : await ToSummaryAsync(latest, ct),
            questions);
    }

    private async Task<OnboardingSubmissionSummaryDto> ToSummaryAsync(
        OnboardingSubmission submission,
        CancellationToken ct)
    {
        var matchedPlan = submission.MatchedPlanId is Guid matchedPlanId
            ? await workoutPlanRepository.GetByIdAsync(matchedPlanId, ct)
            : null;
        return new OnboardingSubmissionSummaryDto(
            submission.Id,
            submission.OperationId,
            submission.SubmittedAt,
            submission.Status.ToString(),
            JsonSerializer.Deserialize<Dictionary<string, string>>(submission.AnswersJson) ?? [],
            JsonSerializer.Deserialize<List<DayOfWeek>>(submission.SelectedTrainingDaysJson) ?? [],
            submission.MatchedRuleId,
            submission.MatchedPlanId,
            matchedPlan?.Name,
            submission.EnrollmentId);
    }
}
