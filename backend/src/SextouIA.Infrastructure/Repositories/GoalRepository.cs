using Microsoft.EntityFrameworkCore;
using SextouIA.Application.Goals;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class GoalRepository(AppDbContext db) : IGoalRepository
{
    public Task<Goal?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Goals.FirstOrDefaultAsync(g => g.Id == id && g.UserId == userId, cancellationToken);

    public Task<Goal?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Goals
            .FromSql($"SELECT * FROM goals WHERE id = {id} AND user_id = {userId} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<Goal>> ListAsync(Guid userId, GoalStatus? status, CancellationToken cancellationToken = default)
    {
        var query = db.Goals.AsNoTracking().Where(g => g.UserId == userId);
        if (status is { } s) query = query.Where(g => g.Status == s);

        // Ativas primeiro (prazo mais próximo antes), depois concluídas mais recentes.
        return await query
            .OrderBy(g => g.Status)
            .ThenBy(g => g.Deadline == null)
            .ThenBy(g => g.Deadline)
            .ThenByDescending(g => g.CompletedAt)
            .ThenByDescending(g => g.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Goal goal, CancellationToken cancellationToken = default)
    {
        db.Goals.Add(goal);
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    public async Task DeleteAsync(Goal goal, bool removeDeposits, CancellationToken cancellationToken = default)
    {
        if (removeDeposits)
        {
            var deposits = await db.Transactions
                .Where(t => t.GoalId == goal.Id && t.UserId == goal.UserId)
                .ToListAsync(cancellationToken);
            db.Transactions.RemoveRange(deposits);
        }

        db.Goals.Remove(goal);
        await db.SaveChangesAsync(cancellationToken); // uma transação do banco: despesas e meta juntas
    }
}
