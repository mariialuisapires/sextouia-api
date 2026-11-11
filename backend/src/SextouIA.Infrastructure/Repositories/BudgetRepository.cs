using Microsoft.EntityFrameworkCore;
using Npgsql;
using SextouIA.Application.Budgets;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class BudgetRepository(AppDbContext db) : IBudgetRepository
{
    public Task<WeeklyBudget?> GetByWeekAsync(Guid userId, DateOnly weekStart, CancellationToken cancellationToken = default) =>
        db.WeeklyBudgets
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.UserId == userId && b.WeekStart == weekStart, cancellationToken);

    public async Task<WeeklyBudget> AddOrGetExistingAsync(WeeklyBudget budget, CancellationToken cancellationToken = default)
    {
        db.WeeklyBudgets.Add(budget);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            db.Entry(budget).State = EntityState.Detached;
            return budget;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // O Dashboard e a lista de transações pedem o orçamento ao mesmo tempo; um dos dois cria primeiro.
            db.Entry(budget).State = EntityState.Detached;
            return await GetByWeekAsync(budget.UserId, budget.WeekStart, cancellationToken)
                ?? throw new InvalidOperationException("Orçamento da semana não encontrado após conflito de criação.", ex);
        }
    }

    public async Task<IReadOnlyList<WeeklyBudget>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.WeeklyBudgets
            .AsNoTracking()
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.WeekStart)
            .ToListAsync(cancellationToken);

    public Task UpdateTotalBudgetAsync(Guid budgetId, decimal totalBudget, CancellationToken cancellationToken = default) =>
        db.WeeklyBudgets
            .Where(b => b.Id == budgetId)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.TotalBudget, totalBudget), cancellationToken);

    public Task CloseEndedAsync(Guid userId, DateOnly today, DateTime closedAt, CancellationToken cancellationToken = default) =>
        db.WeeklyBudgets
            .Where(b => b.UserId == userId && b.Status == BudgetStatus.Active && b.WeekEnd < today)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Status, BudgetStatus.Closed)
                .SetProperty(b => b.ClosedAt, closedAt), cancellationToken);
}
