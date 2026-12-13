namespace BootyByBeighley.Application.Features.Onboarding;

public sealed record QuestionnaireDto(
    Guid Id,
    int QuestionNumber,
    string Key,
    string Question,
    List<string> Options);

public sealed record OnboardingStatusDto(
    bool IsComplete,
    bool HasSubmission,
    bool RequiresOnboarding,
    bool RequiresCoachReview,
    bool RequiresStudentAcceptance,
    DateTime? LastSubmittedAt,
    OnboardingSubmissionSummaryDto? LatestSubmission,
    List<QuestionnaireDto> Questions);

public sealed record OnboardingSubmissionSummaryDto(
    Guid Id,
    Guid OperationId,
    DateTime SubmittedAt,
    string Status,
    Dictionary<string, string> Answers,
    List<DayOfWeek> SelectedTrainingDays,
    Guid? MatchedRuleId,
    Guid? MatchedPlanId,
    string? MatchedPlanName,
    Guid? EnrollmentId);
