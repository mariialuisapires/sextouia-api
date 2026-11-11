using Microsoft.EntityFrameworkCore;
using SextouIA.Application.Suggestions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class SuggestionRepository(AppDbContext db) : ISuggestionRepository
{
    public async Task<IReadOnlyList<AiSuggestion>> GetLatestBatchAsync(Guid userId, Guid weeklyBudgetId, CancellationToken cancellationToken = default)
    {
        var query = db.AiSuggestions.AsNoTracking().Where(s => s.UserId == userId && s.WeeklyBudgetId == weeklyBudgetId);
        var latest = await query.MaxAsync(s => (DateTime?)s.CreatedAt, cancellationToken);
        if (latest is null) return [];

        return await query.Where(s => s.CreatedAt == latest).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AiSuggestion>> GetBatchOfForUpdateAsync(Guid userId, Guid suggestionId, CancellationToken cancellationToken = default)
    {
        var one = await db.AiSuggestions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == suggestionId && s.UserId == userId, cancellationToken);
        if (one is null) return [];

        return await db.AiSuggestions
            .Where(s => s.UserId == userId && s.WeeklyBudgetId == one.WeeklyBudgetId && s.CreatedAt == one.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddBatchAsync(IReadOnlyList<AiSuggestion> batch, CancellationToken cancellationToken = default)
    {
        db.AiSuggestions.AddRange(batch);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    public Task<int> CountReadTipsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.AiSuggestions.CountAsync(s => s.UserId == userId && s.Type == SuggestionType.Tip && s.IsRead, cancellationToken);
}
