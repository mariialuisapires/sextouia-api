using SextouIA.Application.Categorization;

namespace SextouIA.Application.AI;

/// <summary>
/// Acesso ao LLM (Claude). Sem AI:ApiKey, IsConfigured é false e quem usa cai nas regras.
/// Qualquer falha (rede, limite, recusa, resposta inválida) vira AIUnavailableException,
/// para quem chamou usar o caminho por regras.
/// </summary>
public interface IAIService
{
    bool IsConfigured { get; }

    /// <summary>Sugere uma categoria (pelo nome, da lista dada) para cada transação. Itens sem palpite ficam de fora.</summary>
    Task<IReadOnlyList<AiCategorization>> CategorizeAsync(
        IReadOnlyList<CategorizationItem> items,
        IReadOnlyList<string> categoryNames,
        CancellationToken cancellationToken = default);

    /// <summary>Análise da semana com destaque, insight e 3 dicas.</summary>
    Task<WeeklyAdvice> GenerateWeeklyAdviceAsync(WeeklySnapshot snapshot, CancellationToken cancellationToken = default);
}

/// <param name="Reason">O que na descrição levou à categoria, em poucas palavras.</param>
public record AiCategorization(Guid TransactionId, string CategoryName, decimal Confidence, string? Reason = null);

public record AdviceItem(string Title, string Text);

public record WeeklyAdvice(AdviceItem Headline, string Insight, IReadOnlyList<AdviceItem> Tips, decimal Confidence);

public class AIUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
