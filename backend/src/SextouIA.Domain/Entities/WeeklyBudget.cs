using SextouIA.Domain.Enums;

namespace SextouIA.Domain.Entities;

public class WeeklyBudget
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly WeekStart { get; set; }
    public DateOnly WeekEnd { get; set; }
    public decimal TotalBudget { get; set; }

    /// <summary>Mantido pelo trigger fn_update_budget_spent. Nunca altere pelo código; releia do banco.</summary>
    public decimal TotalSpent { get; set; }

    public BudgetStatus Status { get; set; } = BudgetStatus.Active;
    public DateTime CreatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
}
