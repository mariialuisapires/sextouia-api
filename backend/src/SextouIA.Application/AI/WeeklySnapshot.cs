namespace SextouIA.Application.AI;

/// <summary>
/// Resumo da semana enviado à IA (e usado pelas regras de reserva). Só números agregados e
/// descrições das maiores despesas: nada de e-mail, id ou dados de conta.
/// </summary>
public record WeeklySnapshot(
    string FirstName,
    DateOnly WeekStart,
    DateOnly WeekEnd,
    DateOnly Today,
    int DaysLeft,
    decimal TotalBudget,
    decimal TotalSpent,
    decimal Available,
    decimal PercentSpent,
    decimal IncomeThisWeek,
    decimal SavedInGoalsThisWeek,
    int ExpenseCount,
    IReadOnlyList<CategorySpending> SpendingByCategory,
    IReadOnlyList<CategoryAverage> AveragePreviousWeeks,
    IReadOnlyList<TopExpense> TopExpenses,
    IReadOnlyList<GoalSummary> ActiveGoals);

public record CategorySpending(string Category, decimal Amount, int Count);

public record CategoryAverage(string Category, decimal AveragePerWeek);

public record TopExpense(string Description, decimal Amount, string Category, DateOnly Date);

public record GoalSummary(string Title, decimal TargetAmount, decimal CurrentAmount, DateOnly? Deadline, decimal? WeeklyAmount);
