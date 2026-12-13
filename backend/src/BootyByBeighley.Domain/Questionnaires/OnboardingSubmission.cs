using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.Questionnaires;

public class OnboardingSubmission : Entity
{
    public Guid UserId { get; private set; }
    public Guid OperationId { get; private set; }
    public string AnswersJson { get; private set; } = string.Empty;
    public string SelectedTrainingDaysJson { get; private set; } = string.Empty;
    public DateTime SubmittedAt { get; private set; }
    public OnboardingSubmissionStatus Status { get; private set; }
    public Guid? MatchedRuleId { get; private set; }
    public Guid? MatchedPlanId { get; private set; }
    public Guid? EnrollmentId { get; private set; }
    public Guid? SourceEnrollmentId { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public Guid? ReviewedByCoachId { get; private set; }

    private OnboardingSubmission() { }

    public static OnboardingSubmission Create(
        Guid userId,
        Guid operationId,
        string answersJson,
        string selectedTrainingDaysJson,
        DateTime submittedAt,
        Guid? sourceEnrollmentId = null)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("A user id is required.", nameof(userId));
        if (operationId == Guid.Empty)
            throw new ArgumentException("An operation id is required.", nameof(operationId));
        if (string.IsNullOrWhiteSpace(answersJson))
            throw new ArgumentException("Answers are required.", nameof(answersJson));
        if (string.IsNullOrWhiteSpace(selectedTrainingDaysJson))
            throw new ArgumentException("Selected training days are required.", nameof(selectedTrainingDaysJson));
        if (submittedAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("SubmittedAt must be UTC.", nameof(submittedAt));

        return new OnboardingSubmission
        {
            UserId = userId,
            OperationId = operationId,
            AnswersJson = answersJson,
            SelectedTrainingDaysJson = selectedTrainingDaysJson,
            SubmittedAt = submittedAt,
            Status = OnboardingSubmissionStatus.CoachReview,
            SourceEnrollmentId = sourceEnrollmentId
        };
    }

    public void MarkMatched(Guid matchedPlanId, Guid enrollmentId, Guid? matchedRuleId = null)
    {
        if (matchedPlanId == Guid.Empty)
            throw new ArgumentException("A matched plan id is required.", nameof(matchedPlanId));
        if (enrollmentId == Guid.Empty)
            throw new ArgumentException("An enrollment id is required.", nameof(enrollmentId));

        Status = OnboardingSubmissionStatus.Matched;
        MatchedPlanId = matchedPlanId;
        EnrollmentId = enrollmentId;
        MatchedRuleId = matchedRuleId;
    }

    public void RequestPhaseCoachApproval(Guid? matchedPlanId, Guid? matchedRuleId)
    {
        Status = OnboardingSubmissionStatus.PhaseCoachApproval;
        MatchedPlanId = matchedPlanId;
        MatchedRuleId = matchedRuleId;
    }

    public void ApprovePhaseRecommendation(Guid planId, Guid coachId, DateTime reviewedAt)
    {
        if (Status != OnboardingSubmissionStatus.PhaseCoachApproval)
            throw new InvalidOperationException("Only pending phase recommendations can be approved.");
        if (planId == Guid.Empty)
            throw new ArgumentException("A recommended plan id is required.", nameof(planId));
        if (coachId == Guid.Empty)
            throw new ArgumentException("A coach id is required.", nameof(coachId));
        if (reviewedAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("ReviewedAt must be UTC.", nameof(reviewedAt));

        Status = OnboardingSubmissionStatus.PhaseStudentAcceptance;
        MatchedPlanId = planId;
        ReviewedAt = reviewedAt;
        ReviewedByCoachId = coachId;
    }

    public void AcceptPhaseRecommendation(Guid enrollmentId)
    {
        if (Status != OnboardingSubmissionStatus.PhaseStudentAcceptance)
            throw new InvalidOperationException("Only coach-approved phase recommendations can be accepted.");
        if (enrollmentId == Guid.Empty)
            throw new ArgumentException("An enrollment id is required.", nameof(enrollmentId));

        Status = OnboardingSubmissionStatus.Matched;
        EnrollmentId = enrollmentId;
    }

    public void AssignByCoach(Guid matchedPlanId, Guid enrollmentId, Guid coachId, DateTime reviewedAt)
    {
        if (Status != OnboardingSubmissionStatus.CoachReview)
            throw new InvalidOperationException("Only pending onboarding reviews can be assigned.");
        if (coachId == Guid.Empty)
            throw new ArgumentException("A coach id is required.", nameof(coachId));
        if (reviewedAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("ReviewedAt must be UTC.", nameof(reviewedAt));

        MarkMatched(matchedPlanId, enrollmentId);
        ReviewedAt = reviewedAt;
        ReviewedByCoachId = coachId;
    }
}
