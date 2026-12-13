using BootyByBeighley.Domain.Common;

namespace BootyByBeighley.Domain.Questionnaires;

public class QuestionnaireResponse : Entity
{
    public Guid UserId { get; private set; }
    public Guid QuestionnaireId { get; private set; }
    public Guid? SubmissionId { get; private set; }
    public OnboardingSubmission? Submission { get; private set; }
    public string SelectedAnswer { get; private set; } = string.Empty;
    public DateTime AnsweredAt { get; private set; }

    private QuestionnaireResponse() { }

    public static QuestionnaireResponse Create(
        Guid userId,
        Guid questionnaireId,
        string selectedAnswer)
    {
        return CreateCore(null, userId, questionnaireId, selectedAnswer, DateTime.UtcNow);
    }

    public static QuestionnaireResponse Create(
        Guid submissionId,
        Guid userId,
        Guid questionnaireId,
        string selectedAnswer,
        DateTime answeredAt)
    {
        if (submissionId == Guid.Empty)
            throw new ArgumentException("SubmissionId is required", nameof(submissionId));

        return CreateCore(submissionId, userId, questionnaireId, selectedAnswer, answeredAt);
    }

    private static QuestionnaireResponse CreateCore(
        Guid? submissionId,
        Guid userId,
        Guid questionnaireId,
        string selectedAnswer,
        DateTime answeredAt)
    {
        if (string.IsNullOrWhiteSpace(selectedAnswer))
            throw new ArgumentException("SelectedAnswer is required", nameof(selectedAnswer));
        if (answeredAt.Kind != DateTimeKind.Utc)
            throw new ArgumentException("AnsweredAt must be UTC", nameof(answeredAt));

        return new QuestionnaireResponse
        {
            UserId = userId,
            QuestionnaireId = questionnaireId,
            SubmissionId = submissionId,
            SelectedAnswer = selectedAnswer,
            AnsweredAt = answeredAt
        };
    }

    public static QuestionnaireResponse Reconstitute(
        Guid id,
        Guid userId,
        Guid questionnaireId,
        string selectedAnswer,
        DateTime answeredAt)
    {
        return new QuestionnaireResponse
        {
            Id = id,
            UserId = userId,
            QuestionnaireId = questionnaireId,
            SelectedAnswer = selectedAnswer,
            AnsweredAt = answeredAt
        };
    }
}
