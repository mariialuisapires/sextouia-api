using Microsoft.Extensions.Logging;
using SextouIA.Application.AI;
using SextouIA.Application.Categorization;
using SextouIA.Domain.Entities;

namespace SextouIA.Infrastructure.Categorization;

/// <summary>
/// "LLM com fallback de regras" (CLAUDE.md): o Claude categoriza primeiro; o que ele não resolver
/// com confiança suficiente, ou tudo se a IA falhar ou não estiver configurada, vai para as regras.
/// </summary>
public sealed class AiCategorizer(IAIService ai, RuleBasedCategorizer rules, ILogger<AiCategorizer> logger) : ICategorizer
{
    /// <summary>Abaixo disso, a resposta da IA é descartada e as regras tentam.</summary>
    public const decimal MinConfidence = 0.6m;

    public async Task<IReadOnlyList<CategorySuggestion>> SuggestAsync(
        IReadOnlyList<CategorizationItem> items, IReadOnlyList<Category> categories, CancellationToken cancellationToken = default)
    {
        var chosen = new Dictionary<Guid, CategorySuggestion>();

        if (ai.IsConfigured && items.Count > 0)
        {
            // Personalizadas primeiro: se o usuário criou uma categoria com o mesmo nome, ela ganha.
            var byName = categories
                .OrderBy(c => c.UserId is null)
                .GroupBy(c => c.Name)
                .ToDictionary(g => g.Key, g => g.First().Id);

            try
            {
                var typeOf = items.ToDictionary(i => i.TransactionId, i => i.Type);
                var answers = await ai.CategorizeAsync(items, byName.Keys.ToList(), cancellationToken);
                foreach (var a in answers)
                {
                    // Receita só cai numa origem (Salário, Freelance, Investimentos, Outros); despesa, nunca em Salário/Freelance.
                    if (a.Confidence >= MinConfidence
                        && typeOf.TryGetValue(a.TransactionId, out var type)
                        && IncomeOrigins.Fits(a.CategoryName, type)
                        && byName.TryGetValue(a.CategoryName, out var categoryId))
                        chosen[a.TransactionId] = new CategorySuggestion(a.TransactionId, categoryId, CategorySuggestion.Ai, a.Reason);
                }
            }
            catch (AIUnavailableException ex)
            {
                logger.LogInformation("Categorização pela IA indisponível ({Reason}); usando só as regras.", ex.Message);
            }
        }

        var remaining = items.Where(i => !chosen.ContainsKey(i.TransactionId)).ToList();
        foreach (var s in await rules.SuggestAsync(remaining, categories, cancellationToken))
            chosen[s.TransactionId] = s;

        return chosen.Values.ToList();
    }
}
