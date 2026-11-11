using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Goals;

public interface IGoalRepository
{
    /// <summary>Meta do usuário, pronta para ser alterada e salva.</summary>
    Task<Goal?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Goal>> ListAsync(Guid userId, GoalStatus? status, CancellationToken cancellationToken = default);

    Task AddAsync(Goal goal, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Apaga a meta. Com <paramref name="removeDeposits"/>, apaga junto as despesas dos aportes
    /// (o trigger devolve o valor ao saldo das semanas); sem, elas ficam como despesas comuns
    /// (goal_id vira NULL pelo ON DELETE SET NULL). Tudo numa única gravação.
    /// </summary>
    Task DeleteAsync(Goal goal, bool removeDeposits, CancellationToken cancellationToken = default);
}
