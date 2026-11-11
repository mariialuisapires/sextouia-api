using SextouIA.Domain.Entities;

namespace SextouIA.Application.Transactions;

public interface ITransactionRepository
{
    /// <summary>Leitura: transação do usuário com a categoria, lida direto do banco.</summary>
    Task<Transaction?> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    /// <summary>Para alterar ou apagar: transação do usuário sem a categoria carregada.</summary>
    Task<Transaction?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Transaction>> ListAsync(Guid userId, TransactionFilter filter, CancellationToken cancellationToken = default);

    Task AddAsync(Transaction transaction, CancellationToken cancellationToken = default);

    /// <summary>Insere várias transações num único SaveChanges (importação de extrato).</summary>
    Task AddRangeAsync(IReadOnlyList<Transaction> items, CancellationToken cancellationToken = default);

    /// <summary>Transações sem categoria do usuário, prontas para receber categoria e salvar.</summary>
    Task<IReadOnlyList<Transaction>> ListUncategorizedForUpdateAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Salva as alterações feitas numa transação obtida por <see cref="GetForUpdateAsync"/>.</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task RemoveAsync(Transaction transaction, CancellationToken cancellationToken = default);

    /// <summary>Contagens para as conquistas: total, sem categoria e importadas (OFX/CSV).</summary>
    Task<TransactionStats> GetStatsAsync(Guid userId, CancellationToken cancellationToken = default);
}

public record TransactionStats(int Total, int Uncategorized, int Imported);
