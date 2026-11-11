using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Budgets;

public record BudgetDto(
    Guid Id,
    DateOnly WeekStart,
    DateOnly WeekEnd,
    decimal TotalBudget,
    decimal TotalSpent,
    decimal Available,
    decimal PercentSpent,
    BudgetStatus Status)
{
    public static BudgetDto From(WeeklyBudget budget) => new(
        budget.Id,
        budget.WeekStart,
        budget.WeekEnd,
        budget.TotalBudget,
        budget.TotalSpent,
        Available: budget.TotalBudget - budget.TotalSpent,
        PercentSpent: budget.TotalBudget > 0 ? Math.Round(budget.TotalSpent / budget.TotalBudget * 100, 1) : 0,
        budget.Status);
}
