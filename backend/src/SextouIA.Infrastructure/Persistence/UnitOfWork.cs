using SextouIA.Application.Common;

namespace SextouIA.Infrastructure.Persistence;

public class UnitOfWork(AppDbContext db) : IUnitOfWork
{
    public async Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default)
    {
        // Os SaveChanges feitos dentro de "work" entram nesta transação (o EF usa a transação aberta do contexto).
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result; // sem commit (exceção), o Dispose desfaz tudo
    }
}
