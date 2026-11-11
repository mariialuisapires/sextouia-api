using SextouIA.Application.Budgets;
using SextouIA.Application.Goals;
using SextouIA.Application.Suggestions;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Achievements;

public interface IAchievementRepository
{
    Task<IReadOnlyList<Achievement>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Grava as novas. Se outra requisição gravou a mesma ao mesmo tempo (UNIQUE), ignora.</summary>
    Task AddRangeAsync(IReadOnlyList<Achievement> achievements, CancellationToken cancellationToken = default);
}

public record AchievementDto(
    string Title,
    string Description,
    string Icon,
    AchievementType Type,
    bool Unlocked,
    DateTime? UnlockedAt,
    string? Progress);

/// <param name="NewlyUnlocked">Títulos desbloqueados nesta avaliação (para o aviso no app).</param>
public record AchievementsDto(int Unlocked, int Total, IReadOnlyList<AchievementDto> Items, IReadOnlyList<string> NewlyUnlocked);

public class AchievementService(
    IAchievementRepository achievements,
    BudgetService budgetService,
    ITransactionRepository transactions,
    IGoalRepository goals,
    ISuggestionRepository suggestions)
{
    /// <summary>Avalia as regras, grava o que acabou de ser conquistado e devolve o catálogo completo.</summary>
    public async Task<AchievementsDto> EvaluateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var saved = (await achievements.ListAsync(userId, cancellationToken)).ToDictionary(a => a.Title);
        var stats = await BuildStatsAsync(userId, cancellationToken);
        var evaluated = AchievementRules.Evaluate(stats, saved.Keys.ToHashSet());

        var fresh = evaluated
            .Where(e => e.Achieved && !saved.ContainsKey(e.Title))
            .Select(e => new Achievement
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = e.Title,
                Description = e.Description,
                Icon = e.Icon,
                Type = e.Type,
            })
            .ToList();

        if (fresh.Count > 0)
        {
            await achievements.AddRangeAsync(fresh, cancellationToken);
            saved = (await achievements.ListAsync(userId, cancellationToken)).ToDictionary(a => a.Title);
        }

        var items = evaluated.Select(e => saved.TryGetValue(e.Title, out var a)
                // Desbloqueada: mostra o texto e o ícone gravados no momento (ex.: o nome da meta).
                ? new AchievementDto(a.Title, a.Description, a.Icon, a.Type, true, a.UnlockedAt, null)
                : new AchievementDto(e.Title, e.Description, e.Icon, e.Type, false, null, e.Progress))
            .ToList();

        return new AchievementsDto(items.Count(i => i.Unlocked), items.Count, items, fresh.Select(f => f.Title).ToList());
    }

    private async Task<AchievementStats> BuildStatsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var weeks = (await budgetService.ListAsync(userId, cancellationToken))
            .Where(b => b.Status == BudgetStatus.Closed)
            .Select(b => new ClosedWeek(b.WeekStart, b.TotalBudget, b.TotalSpent))
            .ToList();

        var txStats = await transactions.GetStatsAsync(userId, cancellationToken);
        var allGoals = await goals.ListAsync(userId, status: null, cancellationToken);

        return new AchievementStats(
            weeks,
            txStats.Total,
            txStats.Uncategorized,
            txStats.Imported,
            GoalsCreated: allGoals.Count,
            CompletedGoals: allGoals
                .Where(g => g.Status == GoalStatus.Completed && g.CompletedAt is not null)
                .Select(g => new CompletedGoal(g.Title, g.Emoji, g.CompletedAt!.Value))
                .ToList(),
            SavedInGoals: allGoals.Sum(g => g.CurrentAmount),
            ReadTips: await suggestions.CountReadTipsAsync(userId, cancellationToken));
    }
}
