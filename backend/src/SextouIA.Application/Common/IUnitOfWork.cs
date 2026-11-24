namespace SextouIA.Application.Common;

/// <summary>
/// Transação explícita do banco. Tudo o que for salvo dentro de <see cref="InTransactionAsync{T}"/>
/// é gravado junto (commit no fim) ou desfeito (se der erro). Os bloqueios de linha
/// (SELECT ... FOR UPDATE) valem até o fim da transação.
/// </summary>
public interface IUnitOfWork
{
    Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default);
}
