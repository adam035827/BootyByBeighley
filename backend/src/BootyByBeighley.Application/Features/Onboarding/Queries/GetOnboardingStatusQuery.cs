using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Application.Features.Onboarding.Queries;

public sealed record GetOnboardingStatusQuery(Guid StudentId) : IQuery<OnboardingStatusDto>;

public sealed class GetOnboardingStatusQueryHandler(
    IOnboardingRepository onboardingRepository,
    IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>> questionnaireHandler)
    : IQueryHandler<GetOnboardingStatusQuery, OnboardingStatusDto>
{
    public async Task<OnboardingStatusDto> ExecuteAsync(
        GetOnboardingStatusQuery query,
        CancellationToken ct)
    {
        var latest = await onboardingRepository.GetLatestAsync(query.StudentId, ct);
        var questions = await questionnaireHandler.ExecuteAsync(new GetActiveQuestionnaireQuery(), ct);
        var requiresCoachReview = latest?.Status == OnboardingSubmissionStatus.CoachReview;
        return new OnboardingStatusDto(
            latest?.Status == OnboardingSubmissionStatus.Matched,
            latest is not null,
            latest is null,
            requiresCoachReview,
            latest?.SubmittedAt,
            latest is null ? null : ToSummary(latest),
            questions);
    }

    private static OnboardingSubmissionSummaryDto ToSummary(OnboardingSubmission submission) => new(
        submission.Id,
        submission.OperationId,
        submission.SubmittedAt,
        submission.Status.ToString(),
        JsonSerializer.Deserialize<Dictionary<string, string>>(submission.AnswersJson) ?? [],
        JsonSerializer.Deserialize<List<DayOfWeek>>(submission.SelectedTrainingDaysJson) ?? [],
        submission.MatchedRuleId,
        submission.MatchedPlanId,
        submission.EnrollmentId);
}
