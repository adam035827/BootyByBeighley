using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;

namespace BootyByBeighley.Application.Features.Onboarding.Queries;

public sealed record GetOnboardingReviewsQuery : IQuery<List<OnboardingReviewDto>>;

public sealed record OnboardingReviewDto(
    Guid Id,
    Guid StudentId,
    string StudentName,
    string StudentEmail,
    Dictionary<string, string> Answers,
    List<DayOfWeek> SelectedTrainingDays,
    DateTime SubmittedAt);

public sealed class GetOnboardingReviewsQueryHandler(
    IOnboardingRepository onboardingRepository,
    IUserRepository userRepository)
    : IQueryHandler<GetOnboardingReviewsQuery, List<OnboardingReviewDto>>
{
    public async Task<List<OnboardingReviewDto>> ExecuteAsync(
        GetOnboardingReviewsQuery query,
        CancellationToken ct)
    {
        var submissions = await onboardingRepository.GetPendingCoachReviewsAsync(ct);
        var reviews = new List<OnboardingReviewDto>(submissions.Count);
        foreach (var submission in submissions)
        {
            var student = await userRepository.GetByIdAsync(submission.UserId, ct);
            if (student is null)
                continue;

            reviews.Add(new OnboardingReviewDto(
                submission.Id,
                submission.UserId,
                $"{student.FirstName} {student.LastName}".Trim(),
                student.Email,
                JsonSerializer.Deserialize<Dictionary<string, string>>(submission.AnswersJson) ?? [],
                JsonSerializer.Deserialize<List<DayOfWeek>>(submission.SelectedTrainingDaysJson) ?? [],
                submission.SubmittedAt));
        }

        return reviews;
    }
}
