using System.Globalization;
using System.Text;
using SextouIA.Application.Budgets;
using SextouIA.Application.Common;
using SextouIA.Application.Transactions;
using SextouIA.Domain;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Imports;

/// <param name="Skipped">
/// Linhas descartadas por data ou valor ilegível, ou valor zerado. Diferente de Duplicates e SkippedFuture,
/// que são descartes esperados: estas podem ser gastos de verdade que ficaram fora do saldo.
/// </param>
/// <param name="SkippedLines">Até <see cref="ImportService.MaxSkippedLines"/> exemplos, na ordem do arquivo.</param>
public record ImportResult(
    TransactionSource Format,
    int Imported,
    int Duplicates,
    int SkippedFuture,
    DateOnly? From,
    DateOnly? To,
    int Skipped,
    IReadOnlyList<SkippedLine> SkippedLines);

/// <summary>
/// Importa extrato OFX ou CSV. As transações entram sem categoria (is_categorized = false);
/// a categorização é um passo separado (POST /api/transactions/categorize).
/// </summary>
public class ImportService(
    ITransactionRepository transactions,
    BudgetService budgetService,
    IDateProvider dates,
    IEnumerable<IStatementParser> parsers)
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxTransactions = 2000;
    public const int MaxSkippedLines = 20;

    /// <param name="creditCard">
    /// CSV de fatura de cartão: as compras vêm com valor positivo, então os sinais são invertidos.
    /// (No OFX o padrão já é compra negativa, inclusive no cartão.)
    /// </param>
    public async Task<ImportResult> ImportAsync(
        Guid userId, string fileName, byte[] content, bool creditCard, CancellationToken cancellationToken = default)
    {
        if (content.Length == 0) throw new BusinessRuleException("O arquivo está vazio.");
        if (content.Length > MaxFileBytes) throw new BusinessRuleException("O arquivo passa de 2 MB. Exporte um período menor.");

        var parser = parsers.FirstOrDefault(p => p.CanParse(fileName, content))
            ?? throw new BusinessRuleException("Formato não reconhecido. Envie um extrato OFX ou CSV.");

        var statement = parser.Parse(content);
        var parsed = statement.Transactions;
        if (parsed.Count == 0) throw new BusinessRuleException("Não encontrei transações neste arquivo.");
        if (parsed.Count > MaxTransactions)
            throw new BusinessRuleException($"O arquivo tem mais de {MaxTransactions} transações. Exporte um período menor.");

        var invert = creditCard && parser.Format == TransactionSource.Csv;
        var today = dates.Today;

        // Linhas descartadas pelo leitor (data/valor ilegível ou valor zerado): a pessoa é avisada,
        // porque podem ser gastos de verdade que ficariam fora do saldo.
        var skipped = statement.Skipped;
        var skippedLines = skipped.Take(MaxSkippedLines).ToList();

        var future = parsed.Count(p => p.Date > today);
        var valid = parsed.Where(p => p.Date <= today).ToList();
        if (valid.Count == 0)
            return new ImportResult(parser.Format, 0, 0, future, null, null, skipped.Count, skippedLines);

        var from = valid.Min(p => p.Date);
        var to = valid.Max(p => p.Date);

        // Reimportar o mesmo extrato não duplica: conta quantas vezes cada (data, valor, tipo, descrição)
        // já existe no período. Duas compras iguais no mesmo dia continuam valendo como duas.
        var existing = await transactions.ListAsync(userId, new TransactionFilter { From = from, To = to }, cancellationToken);
        var alreadyThere = existing
            .GroupBy(t => DedupKey(t.Date, t.Amount, t.Type, t.Description))
            .ToDictionary(g => g.Key, g => g.Count());

        var budgetByWeek = new Dictionary<DateOnly, Guid>();
        var toAdd = new List<Transaction>();
        var duplicates = 0;

        foreach (var p in valid)
        {
            var signed = invert ? -p.Amount : p.Amount;
            var type = signed < 0 ? TransactionType.Expense : TransactionType.Income;
            var amount = Math.Abs(signed);
            var description = CleanDescription(p.Description);

            var key = DedupKey(p.Date, amount, type, description);
            if (alreadyThere.TryGetValue(key, out var count) && count > 0)
            {
                alreadyThere[key] = count - 1;
                duplicates++;
                continue;
            }

            var weekStart = Week.StartOf(p.Date);
            if (!budgetByWeek.TryGetValue(weekStart, out var budgetId))
            {
                budgetId = (await budgetService.GetOrCreateForDateAsync(userId, p.Date, cancellationToken)).Id;
                budgetByWeek[weekStart] = budgetId;
            }

            toAdd.Add(new Transaction
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                WeeklyBudgetId = budgetId,
                Description = description,
                Amount = amount,
                Date = p.Date,
                Type = type,
                Source = parser.Format,
                IsCategorized = false,
            });
        }

        if (toAdd.Count > 0)
            await transactions.AddRangeAsync(toAdd, cancellationToken); // um SaveChanges; o trigger atualiza cada semana

        return new ImportResult(parser.Format, toAdd.Count, duplicates, future, from, to, skipped.Count, skippedLines);
    }

    private static string CleanDescription(string raw)
    {
        var text = string.Join(' ', raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length == 0) return "Transação importada";
        return text.Length > 255 ? text[..255] : text;
    }

    private static string DedupKey(DateOnly date, decimal amount, TransactionType type, string description) =>
        $"{date:yyyy-MM-dd}|{amount.ToString("0.00", CultureInfo.InvariantCulture)}|{type}|{Normalize(description)}";

    private static string Normalize(string text) =>
        string.Join(' ', text.ToUpperInvariant().Normalize(NormalizationForm.FormC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
