using BootyByBeighley.Application.Common.Interfaces;
using BootyByBeighley.Domain.Questionnaires;
using BootyByBeighley.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BootyByBeighley.Infrastructure.Repositories;

internal sealed class QuestionnaireRepository(AppDbContext context) : IQuestionnaireRepository
{
    public Task<List<Questionnaire>> GetActiveAsync(CancellationToken ct) =>
        context.Questionnaires
            .Where(question => question.IsActive)
            .OrderBy(question => question.QuestionNumber)
            .ToListAsync(ct);

    public Task<DateTime?> GetLatestAnsweredAtAsync(Guid userId, CancellationToken ct) =>
        context.QuestionnaireResponses
            .Where(response => response.UserId == userId)
            .MaxAsync(response => (DateTime?)response.AnsweredAt, ct);
}
