using SextouIA.Domain.Enums;

namespace SextouIA.Domain.Entities;

public class Transaction
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public Guid? WeeklyBudgetId { get; set; }

    /// <summary>Preenchido quando a despesa é um aporte em meta. Excluir a despesa desfaz o aporte.</summary>
    public Guid? GoalId { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public TransactionType Type { get; set; }
    public TransactionSource Source { get; set; } = TransactionSource.Manual;
    public bool IsCategorized { get; set; }
    public string? Notes { get; set; }

    // Preenchidos pelo banco (DEFAULT CURRENT_TIMESTAMP e trigger trg_transactions_updated_at).
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
