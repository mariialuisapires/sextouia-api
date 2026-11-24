using SextouIA.Domain.Enums;

namespace SextouIA.Application.Imports;

/// <summary>Uma linha do extrato. Amount vem com sinal: negativo = saída (despesa), positivo = entrada (receita).</summary>
public record ParsedTransaction(DateOnly Date, decimal Amount, string Description);

/// <summary>
/// Linha do extrato que não virou transação. Position é a linha do arquivo (CSV) ou a ordem do lançamento (OFX);
/// Preview é um trecho da linha original, para a pessoa achar o lançamento e lançar à mão se for o caso.
/// </summary>
public record SkippedLine(int Position, string Reason, string Preview)
{
    public const int MaxPreview = 80;

    public static string Cut(string text)
    {
        var clean = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return clean.Length > MaxPreview ? clean[..(MaxPreview - 1)] + "…" : clean;
    }
}

/// <summary>Resultado da leitura: as transações e as linhas descartadas, com o motivo.</summary>
public record ParsedStatement(IReadOnlyList<ParsedTransaction> Transactions, IReadOnlyList<SkippedLine> Skipped);

/// <summary>Leitor de um formato de extrato (OFX ou CSV).</summary>
public interface IStatementParser
{
    TransactionSource Format { get; }

    /// <summary>Este leitor entende o arquivo? (pela extensão e/ou pelo conteúdo)</summary>
    bool CanParse(string fileName, byte[] content);

    /// <summary>
    /// Lê as transações e informa as linhas descartadas (data ou valor ilegível). Arquivo ilegível,
    /// ou sem nenhuma linha aproveitável, lança BusinessRuleException com mensagem para o usuário.
    /// </summary>
    ParsedStatement Parse(byte[] content);
}
