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
}
