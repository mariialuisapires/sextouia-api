using Microsoft.EntityFrameworkCore;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.Infrastructure.Repositories;

public class TransactionRepository(AppDbContext db) : ITransactionRepository
{
    public Task<Transaction?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Transactions
            .AsNoTracking()
            .Include(t => t.Category)
            .FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken);

    public Task<Transaction?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken cancellationToken = default) =>
        db.Transactions.FirstOrDefaultAsync(t => t.Id == id && t.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Transaction>> ListAsync(Guid userId, TransactionFilter filter, CancellationToken cancellationToken = default)
    {
        var query = db.Transactions
            .AsNoTracking()
            .Include(t => t.Category)
            .Where(t => t.UserId == userId);

        if (filter.Type is { } type) query = query.Where(t => t.Type == type);
        if (filter.Uncategorized is { } uncategorized) query = query.Where(t => t.IsCategorized != uncategorized);
        if (filter.From is { } from) query = query.Where(t => t.Date >= from);
        if (filter.To is { } to) query = query.Where(t => t.Date <= to);

        query = query.OrderByDescending(t => t.Date).ThenByDescending(t => t.CreatedAt);
        if (filter.Limit is { } limit) query = query.Take(limit);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task AddRangeAsync(IReadOnlyList<Transaction> items, CancellationToken cancellationToken = default)
    {
        db.Transactions.AddRange(items);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Transaction>> ListUncategorizedForUpdateAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Transactions
            .Where(t => t.UserId == userId && !t.IsCategorized)
            .OrderByDescending(t => t.Date)
            .ToListAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);

    public async Task RemoveAsync(Transaction transaction, CancellationToken cancellationToken = default)
    {
        db.Transactions.Remove(transaction);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<TransactionStats> GetStatsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var mine = db.Transactions.Where(t => t.UserId == userId);
        return new TransactionStats(
            await mine.CountAsync(cancellationToken),
            await mine.CountAsync(t => !t.IsCategorized, cancellationToken),
            await mine.CountAsync(t => t.Source != TransactionSource.Manual, cancellationToken));
    }
}
