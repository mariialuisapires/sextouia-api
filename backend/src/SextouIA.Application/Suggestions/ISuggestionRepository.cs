using SextouIA.Domain.Entities;

namespace SextouIA.Application.Suggestions;

public interface ISuggestionRepository
{
    /// <summary>Lote mais recente de sugestões do orçamento (todas as linhas com o maior created_at).</summary>
    Task<IReadOnlyList<AiSuggestion>> GetLatestBatchAsync(Guid userId, Guid weeklyBudgetId, CancellationToken cancellationToken = default);

    /// <summary>As linhas do mesmo lote da sugestão (mesmo orçamento e created_at), prontas para alterar.</summary>
    Task<IReadOnlyList<AiSuggestion>> GetBatchOfForUpdateAsync(Guid userId, Guid suggestionId, CancellationToken cancellationToken = default);

    /// <summary>Grava o lote num único SaveChanges: o created_at (CURRENT_TIMESTAMP da transação) sai igual em todas.</summary>
    Task AddBatchAsync(IReadOnlyList<AiSuggestion> batch, CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>Quantas dicas (type = tip) o usuário já leu: conquista "Conselheiro".</summary>
    Task<int> CountReadTipsAsync(Guid userId, CancellationToken cancellationToken = default);
}
