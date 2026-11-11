using SextouIA.Domain.Enums;

namespace SextouIA.Domain.Entities;

public class Goal
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal TargetAmount { get; set; }
    public decimal CurrentAmount { get; set; }
    public DateOnly? Deadline { get; set; }
    public string Emoji { get; set; } = DefaultEmoji;
    public GoalStatus Status { get; set; } = GoalStatus.Active;
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public const string DefaultEmoji = "🎯";

    public decimal Remaining => TargetAmount - CurrentAmount;

    /// <summary>
    /// Quanto guardar por semana para chegar ao alvo até o prazo. Conta as semanas do app
    /// (segunda a domingo) da semana atual até a semana do prazo, inclusive.
    /// Null se a meta não estiver ativa, não tiver prazo ou o prazo já tiver passado.
    /// </summary>
    public SavingPlan? GetSavingPlan(DateOnly today)
    {
        if (Status != GoalStatus.Active || Deadline is not { } deadline || deadline < today)
            return null;

        var weeks = (Week.StartOf(deadline).DayNumber - Week.StartOf(today).DayNumber) / 7 + 1;
        // Arredonda para cima no centavo: guardando esse valor toda semana, a meta fecha no prazo.
        var perWeek = Math.Ceiling(Remaining * 100 / weeks) / 100;
        return new SavingPlan(weeks, perWeek);
    }

    public bool IsDeadlinePassed(DateOnly today) => Status == GoalStatus.Active && Deadline < today;

    /// <summary>
    /// Registra um aporte. Respeita ck_goals_progress (current_amount &lt;= target_amount):
    /// um aporte maior do que o que falta é recusado. Ao atingir o alvo, a meta é concluída.
    /// </summary>
    /// <param name="now">Horário (UTC, sem fuso) para completed_at.</param>
    public void Deposit(decimal amount, DateTime now)
    {
        if (Status != GoalStatus.Active)
            throw new InvalidOperationException("Só é possível fazer aportes em metas ativas.");
        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "O aporte deve ser maior que zero.");
        if (amount > Remaining)
            throw new ArgumentOutOfRangeException(nameof(amount), "O aporte é maior do que o valor que falta para a meta.");

        CurrentAmount += amount;
        CompleteIfReached(now);
    }

    /// <summary>
    /// Desfaz um aporte (quando a despesa do aporte é excluída). Se a meta estava concluída
    /// e ficou abaixo do alvo, volta a ficar ativa.
    /// </summary>
    public void RevertDeposit(decimal amount)
    {
        CurrentAmount = Math.Max(0, CurrentAmount - amount);
        if (Status == GoalStatus.Completed && CurrentAmount < TargetAmount)
        {
            Status = GoalStatus.Active;
            CompletedAt = null;
        }
    }

    /// <summary>
    /// Muda o valor alvo. Não pode ficar abaixo do que já foi guardado. Se igualar, a meta é concluída;
    /// se uma meta concluída ganhar um alvo maior, ela volta a ficar ativa.
    /// </summary>
    public void ChangeTarget(decimal target, DateTime now)
    {
        if (target <= 0)
            throw new ArgumentOutOfRangeException(nameof(target), "O valor alvo deve ser maior que zero.");
        if (target < CurrentAmount)
            throw new ArgumentOutOfRangeException(nameof(target), "O valor alvo não pode ser menor do que o já guardado.");

        TargetAmount = target;

        if (Status == GoalStatus.Completed && CurrentAmount < TargetAmount)
        {
            Status = GoalStatus.Active;
            CompletedAt = null;
        }
        CompleteIfReached(now);
    }

    private void CompleteIfReached(DateTime now)
    {
        if (Status == GoalStatus.Active && CurrentAmount >= TargetAmount)
        {
            Status = GoalStatus.Completed;
            CompletedAt = now;
        }
    }
}

/// <summary>Plano de economia até o prazo: semanas restantes (contando a atual) e valor por semana.</summary>
public record SavingPlan(int WeeksLeft, decimal WeeklyAmount);
