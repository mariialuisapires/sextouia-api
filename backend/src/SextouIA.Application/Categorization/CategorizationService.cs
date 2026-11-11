using SextouIA.Application.Categories;
using SextouIA.Application.Transactions;

namespace SextouIA.Application.Categorization;

public record CategorizeResult(int Categorized, int Remaining, IReadOnlyList<TransactionDto> Transactions);

public class CategorizationService(
    ITransactionRepository transactions,
    ICategoryRepository categories,
    ICategorizer categorizer)
{
    /// <summary>Categoriza todas as transações pendentes do usuário. Devolve as que receberam categoria.</summary>
    public async Task<CategorizeResult> CategorizeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var pending = await transactions.ListUncategorizedForUpdateAsync(userId, cancellationToken);
        if (pending.Count == 0) return new CategorizeResult(0, 0, []);

        var available = await categories.ListAvailableAsync(userId, cancellationToken);
        var items = pending.Select(t => new CategorizationItem(t.Id, t.Description, t.Type)).ToList();
        var suggestions = await categorizer.SuggestAsync(items, available, cancellationToken);

        var byId = pending.ToDictionary(t => t.Id);
        var categoryById = available.ToDictionary(c => c.Id);
        var changed = new List<TransactionDto>();

        foreach (var s in suggestions)
        {
            // Ignora sugestão para transação desconhecida ou categoria que o usuário não pode usar.
            if (!byId.TryGetValue(s.TransactionId, out var t) || !categoryById.TryGetValue(s.CategoryId, out var category))
                continue;

            t.CategoryId = category.Id;
            t.IsCategorized = true;
            // Não liga t.Category à categoria (ela veio sem rastreamento do EF); o DTO recebe a categoria direto.
            changed.Add(TransactionDto.From(t) with { Category = CategoryDto.From(category) });
        }

        // Só a categoria muda: o trigger de total_spent ignora esse UPDATE.
        if (changed.Count > 0) await transactions.SaveChangesAsync(cancellationToken);

        return new CategorizeResult(changed.Count, pending.Count - changed.Count, changed);
    }
}
