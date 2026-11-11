using SextouIA.Domain.Entities;

namespace SextouIA.Application.Budgets;

public interface IBudgetRepository
{
    /// <summary>Lê do banco (sem cache), para refletir o total_spent atualizado pelo trigger.</summary>
    Task<WeeklyBudget?> GetByWeekAsync(Guid userId, DateOnly weekStart, CancellationToken cancellationToken = default);

    /// <summary>
    /// Insere o orçamento. Se outra requisição criou a mesma semana ao mesmo tempo
    /// (UNIQUE user_id, week_start), devolve o que já existe em vez de falhar.
    /// </summary>
    Task<WeeklyBudget> AddOrGetExistingAsync(WeeklyBudget budget, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WeeklyBudget>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Troca o total do orçamento (nova renda semanal). total_spent continua com o trigger.</summary>
    Task UpdateTotalBudgetAsync(Guid budgetId, decimal totalBudget, CancellationToken cancellationToken = default);

    /// <summary>Marca como closed os orçamentos ativos cuja semana já terminou.</summary>
    Task CloseEndedAsync(Guid userId, DateOnly today, DateTime closedAt, CancellationToken cancellationToken = default);
}
