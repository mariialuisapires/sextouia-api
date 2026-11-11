using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Categorization;

public record CategorizationItem(Guid TransactionId, string Description, TransactionType Type);

/// <param name="Source">"ai" (Claude) ou "rules" (palavras-chave).</param>
public record CategorySuggestion(Guid TransactionId, Guid CategoryId, string Source = CategorySuggestion.Rules)
{
    public const string Ai = "ai";
    public const string Rules = "rules";
}

/// <summary>
/// Sugere categorias para transações. Implementação registrada: AiCategorizer
/// (Claude primeiro, RuleBasedCategorizer para o que a IA não resolver).
/// </summary>
public interface ICategorizer
{
    /// <summary>Devolve sugestões só para o que conseguiu categorizar; o resto fica pendente.</summary>
    Task<IReadOnlyList<CategorySuggestion>> SuggestAsync(
        IReadOnlyList<CategorizationItem> items,
        IReadOnlyList<Category> categories,
        CancellationToken cancellationToken = default);
}
