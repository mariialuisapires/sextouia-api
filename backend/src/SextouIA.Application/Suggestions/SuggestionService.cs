using SextouIA.Application.AI;
using SextouIA.Application.Budgets;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Domain;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Suggestions;

public class SuggestionService(
    ISuggestionRepository suggestions,
    BudgetService budgetService,
    ITransactionRepository transactions,
    IGoalRepository goals,
    IUserRepository users,
    IAIService ai,
    IDateProvider dates)
{
    private const int PreviousWeeks = 4;

    /// <summary>Lote mais recente da semana atual, ou null se ainda não foi gerado.</summary>
    public async Task<SuggestionBatchDto?> GetCurrentAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var budget = await budgetService.GetCurrentAsync(userId, cancellationToken);
        var batch = await suggestions.GetLatestBatchAsync(userId, budget.Id, cancellationToken);
        return ToDto(budget, batch);
    }

    /// <summary>Gera uma nova análise da semana: Claude, ou as regras se a IA não estiver disponível.</summary>
    public async Task<SuggestionBatchDto> GenerateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var budget = await budgetService.GetCurrentAsync(userId, cancellationToken);
        var snapshot = await BuildSnapshotAsync(userId, budget, cancellationToken);

        WeeklyAdvice advice;
        if (ai.IsConfigured)
        {
            try
            {
                advice = await ai.GenerateWeeklyAdviceAsync(snapshot, cancellationToken);
            }
            catch (AIUnavailableException)
            {
                advice = RuleBasedAdvice.Create(snapshot);
            }
        }
        else
        {
            advice = RuleBasedAdvice.Create(snapshot);
        }

        var confidence = Math.Round(Math.Clamp(advice.Confidence, 0m, 1m), 2);
        // Vale até o fim do domingo da semana: meia-noite de segunda em Brasília (UTC-3), gravada em UTC.
        var expiresAt = budget.WeekEnd.AddDays(1).ToDateTime(TimeOnly.MinValue).AddHours(3);
        var headlineType = budget.Available < 0 || budget.PercentSpent >= 90 ? SuggestionType.Alert : SuggestionType.WeeklySummary;

        AiSuggestion Row(SuggestionType type, string content) => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            WeeklyBudgetId = budget.Id,
            Type = type,
            Content = content,
            Confidence = confidence,
            ExpiresAt = expiresAt,
        };

        var batch = new List<AiSuggestion>
        {
            Row(headlineType, $"{Clean(advice.Headline.Title)}\n{Clean(advice.Headline.Text)}"),
            Row(SuggestionType.Insight, Clean(advice.Insight)),
        };
        batch.AddRange(advice.Tips.Take(3).Select(t => Row(SuggestionType.Tip, $"{Clean(t.Title)}\n{Clean(t.Text)}")));

        await suggestions.AddBatchAsync(batch, cancellationToken);
        return ToDto(budget, batch)!;
    }

    /// <summary>Útil / não útil. Vale para o lote inteiro da sugestão (a tela avalia a análise toda).</summary>
    public async Task FeedbackAsync(Guid userId, Guid suggestionId, bool useful, CancellationToken cancellationToken = default)
    {
        var batch = await suggestions.GetBatchOfForUpdateAsync(userId, suggestionId, cancellationToken);
        if (batch.Count == 0) throw new NotFoundException("Sugestão não encontrada.");

        foreach (var s in batch)
        {
            s.IsUseful = useful;
            s.IsRead = true;
        }
        await suggestions.SaveChangesAsync(cancellationToken);
    }

    /// <summary>A pessoa abriu a análise: marca o lote como lido (conta para a conquista "Conselheiro").</summary>
    public async Task MarkReadAsync(Guid userId, Guid suggestionId, CancellationToken cancellationToken = default)
    {
        var batch = await suggestions.GetBatchOfForUpdateAsync(userId, suggestionId, cancellationToken);
        if (batch.Count == 0) throw new NotFoundException("Sugestão não encontrada.");
        if (batch.All(s => s.IsRead)) return;

        foreach (var s in batch) s.IsRead = true;
        await suggestions.SaveChangesAsync(cancellationToken);
    }

    public async Task<WeeklySnapshot> BuildSnapshotAsync(Guid userId, BudgetDto budget, CancellationToken cancellationToken = default)
    {
        var today = dates.Today;
        var user = await users.GetByIdAsync(userId, cancellationToken);

        var week = await transactions.ListAsync(userId, new TransactionFilter { From = budget.WeekStart, To = budget.WeekEnd }, cancellationToken);
        var previous = await transactions.ListAsync(userId, new TransactionFilter
        {
            From = budget.WeekStart.AddDays(-7 * PreviousWeeks),
            To = budget.WeekStart.AddDays(-1),
        }, cancellationToken);

        // Aporte em meta conta no orçamento, mas não é "gasto a cortar": fica num campo à parte.
        static bool IsSpending(Transaction t) => t.Type == TransactionType.Expense && t.GoalId is null;
        static string CategoryOf(Transaction t) => t.Category?.Name ?? "Sem categoria";

        var spending = week.Where(IsSpending).ToList();
        var byCategory = spending
            .GroupBy(CategoryOf)
            .Select(g => new CategorySpending(g.Key, g.Sum(t => t.Amount), g.Count()))
            .OrderByDescending(c => c.Amount)
            .ToList();

        var previousSpending = previous.Where(IsSpending).ToList();
        var weeksWithData = Math.Max(previousSpending.Select(t => Week.StartOf(t.Date)).Distinct().Count(), 1);
        var averages = previousSpending
            .GroupBy(CategoryOf)
            .Select(g => new CategoryAverage(g.Key, Math.Round(g.Sum(t => t.Amount) / weeksWithData, 2)))
            .OrderByDescending(a => a.AveragePerWeek)
            .ToList();

        var top = spending
            .OrderByDescending(t => t.Amount)
            .Take(8)
            .Select(t => new TopExpense(t.Description, t.Amount, CategoryOf(t), t.Date))
            .ToList();

        var activeGoals = (await goals.ListAsync(userId, GoalStatus.Active, cancellationToken))
            .Select(g => new GoalSummary(g.Title, g.TargetAmount, g.CurrentAmount, g.Deadline, g.GetSavingPlan(today)?.WeeklyAmount))
            .ToList();

        return new WeeklySnapshot(
            FirstName: user?.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "",
            budget.WeekStart,
            budget.WeekEnd,
            today,
            DaysLeft: Math.Max(budget.WeekEnd.DayNumber - today.DayNumber + 1, 0),
            budget.TotalBudget,
            budget.TotalSpent,
            budget.Available,
            budget.PercentSpent,
            IncomeThisWeek: week.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
            SavedInGoalsThisWeek: week.Where(t => t.GoalId is not null).Sum(t => t.Amount),
            ExpenseCount: spending.Count,
            byCategory,
            averages,
            top,
            activeGoals);
    }

    private static SuggestionBatchDto? ToDto(BudgetDto budget, IReadOnlyList<AiSuggestion> batch)
    {
        var headline = batch.FirstOrDefault(s => s.Type is SuggestionType.WeeklySummary or SuggestionType.Alert);
        var insight = batch.FirstOrDefault(s => s.Type == SuggestionType.Insight);
        if (headline is null || insight is null) return null;

        return new SuggestionBatchDto(
            budget.WeekStart,
            budget.WeekEnd,
            headline.CreatedAt,
            headline.Confidence,
            SuggestionItemDto.From(headline),
            SuggestionItemDto.From(insight),
            batch.Where(s => s.Type == SuggestionType.Tip).Select(SuggestionItemDto.From).ToList(),
            headline.IsUseful);
    }

    private static string Clean(string text) => text.Replace('\n', ' ').Trim();
}
