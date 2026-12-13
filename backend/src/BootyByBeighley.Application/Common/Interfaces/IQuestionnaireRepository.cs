using BootyByBeighley.Domain.Questionnaires;

namespace BootyByBeighley.Application.Common.Interfaces;

public interface IQuestionnaireRepository
{
    Task<List<Questionnaire>> GetActiveAsync(CancellationToken ct);
    Task<DateTime?> GetLatestAnsweredAtAsync(Guid userId, CancellationToken ct);
}
