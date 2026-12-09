using System.ComponentModel.DataAnnotations;
using SextouIA.Application.Categories;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Transactions;

/// <summary>Corpo do POST e do PUT de /api/transactions.</summary>
public record TransactionRequest
{
    [Required(ErrorMessage = "Informe uma descrição.")]
    [MaxLength(255, ErrorMessage = "A descrição pode ter no máximo 255 caracteres.")]
    public string Description { get; init; } = string.Empty;

    [Range(0.01, 99_999_999.99, ErrorMessage = "O valor deve ser maior que zero.")]
    public decimal Amount { get; init; }

    [Required(ErrorMessage = "Informe a data.")]
    public DateOnly? Date { get; init; }

    [Required(ErrorMessage = "Informe se é despesa ou receita.")]
    public TransactionType? Type { get; init; }

    /// <summary>Opcional. Sem categoria, a transação fica como "não categorizada".</summary>
    public Guid? CategoryId { get; init; }

    [MaxLength(1000, ErrorMessage = "As observações podem ter no máximo 1000 caracteres.")]
    public string? Notes { get; init; }
}

/// <summary>Filtros de GET /api/transactions (todos opcionais).</summary>
public record TransactionFilter
{
    public TransactionType? Type { get; init; }

    /// <summary>true = só as que ainda não têm categoria.</summary>
    public bool? Uncategorized { get; init; }

    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }

    [Range(1, 200, ErrorMessage = "O limite deve ficar entre 1 e 200.")]
    public int? Limit { get; init; }
}

public record TransactionDto(
    Guid Id,
    string Description,
    decimal Amount,
    DateOnly Date,
    TransactionType Type,
    TransactionSource Source,
    bool IsCategorized,
    string? Notes,
    CategoryDto? Category,
    Guid? WeeklyBudgetId,
    Guid? GoalId,
    string? CategorySource = null,
    string? CategoryReason = null)
{
    public static TransactionDto From(Transaction t) => new(
        t.Id,
        t.Description,
        t.Amount,
        t.Date,
        t.Type,
        t.Source,
        t.IsCategorized,
        t.Notes,
        t.Category is null ? null : CategoryDto.From(t.Category),
        t.WeeklyBudgetId,
        t.GoalId,
        t.CategorySource,
        t.CategoryReason);
}
