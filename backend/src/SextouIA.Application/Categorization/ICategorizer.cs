using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Categorization;

public record CategorizationItem(Guid TransactionId, string Description, TransactionType Type);

public record CategorySuggestion(Guid TransactionId, Guid CategoryId);

/// <summary>
/// Sugere categorias para transações. Sprint 5: RuleBasedCategorizer (palavras-chave).
/// Sprint 6: LLMService na frente, com as regras como reserva.
/// </summary>
public interface ICategorizer
{
    /// <summary>Devolve sugestões só para o que conseguiu categorizar; o resto fica pendente.</summary>
    Task<IReadOnlyList<CategorySuggestion>> SuggestAsync(
        IReadOnlyList<CategorizationItem> items,
        IReadOnlyList<Category> categories,
        CancellationToken cancellationToken = default);
}
