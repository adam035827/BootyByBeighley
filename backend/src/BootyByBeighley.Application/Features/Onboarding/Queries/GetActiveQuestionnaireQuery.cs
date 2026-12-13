using System.Text.Json;
using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Application.Features.Onboarding.Queries;

public sealed record GetActiveQuestionnaireQuery : IQuery<List<QuestionnaireDto>>;

public sealed class GetActiveQuestionnaireQueryHandler(IQuestionnaireRepository questionnaireRepository)
    : IQueryHandler<GetActiveQuestionnaireQuery, List<QuestionnaireDto>>
{
    public async Task<List<QuestionnaireDto>> ExecuteAsync(
        GetActiveQuestionnaireQuery query,
        CancellationToken ct)
    {
        var questions = await questionnaireRepository.GetActiveAsync(ct);
        return questions
            .Select(question => new QuestionnaireDto(
                question.Id,
                question.QuestionNumber,
                OnboardingQuestionCatalog.Questions
                    .First(definition => definition.QuestionNumber == question.QuestionNumber).Key,
                question.Question,
                JsonSerializer.Deserialize<List<string>>(question.AnswerOptions) ?? []))
            .OrderBy(question => question.QuestionNumber)
            .ToList();
    }
}
