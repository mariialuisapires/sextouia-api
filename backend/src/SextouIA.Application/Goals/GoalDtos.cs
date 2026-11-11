using System.ComponentModel.DataAnnotations;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Goals;

/// <summary>Corpo do POST e do PUT de /api/goals.</summary>
public record GoalRequest
{
    [Required(ErrorMessage = "Dê um nome para a meta.")]
    [MaxLength(100, ErrorMessage = "O nome pode ter no máximo 100 caracteres.")]
    public string Title { get; init; } = string.Empty;

    [Range(0.01, 99_999_999.99, ErrorMessage = "O valor alvo deve ser maior que zero.")]
    public decimal TargetAmount { get; init; }

    /// <summary>Opcional. Não pode ser uma data que já passou.</summary>
    public DateOnly? Deadline { get; init; }

    [MaxLength(1000, ErrorMessage = "A descrição pode ter no máximo 1000 caracteres.")]
    public string? Description { get; init; }

    /// <summary>Opcional; sem emoji, a meta usa 🎯.</summary>
    [MaxLength(16, ErrorMessage = "Escolha um único emoji.")]
    public string? Emoji { get; init; }
}

public record DepositRequest
{
    [Range(0.01, 99_999_999.99, ErrorMessage = "O aporte deve ser maior que zero.")]
    public decimal Amount { get; init; }
}

public record GoalDto(
    Guid Id,
    string Title,
    string? Description,
    decimal TargetAmount,
    decimal CurrentAmount,
    decimal Remaining,
    decimal Percent,
    DateOnly? Deadline,
    string Emoji,
    GoalStatus Status,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    int? WeeksLeft,
    decimal? WeeklyAmount,
    bool DeadlinePassed)
{
    /// <param name="today">Hoje no fuso do app, para calcular quanto guardar por semana.</param>
    public static GoalDto From(Goal g, DateOnly today)
    {
        var plan = g.GetSavingPlan(today);
        return new(
            g.Id,
            g.Title,
            g.Description,
            g.TargetAmount,
            g.CurrentAmount,
            g.Remaining,
            Percent: g.TargetAmount > 0 ? Math.Round(g.CurrentAmount / g.TargetAmount * 100, 1) : 0,
            g.Deadline,
            g.Emoji,
            g.Status,
            g.CreatedAt,
            g.CompletedAt,
            plan?.WeeksLeft,
            plan?.WeeklyAmount,
            g.IsDeadlinePassed(today));
    }
}
