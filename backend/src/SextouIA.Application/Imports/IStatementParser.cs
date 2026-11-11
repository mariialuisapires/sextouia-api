using SextouIA.Domain.Enums;

namespace SextouIA.Application.Imports;

/// <summary>Uma linha do extrato. Amount vem com sinal: negativo = saída (despesa), positivo = entrada (receita).</summary>
public record ParsedTransaction(DateOnly Date, decimal Amount, string Description);

/// <summary>Leitor de um formato de extrato (OFX ou CSV).</summary>
public interface IStatementParser
{
    TransactionSource Format { get; }

    /// <summary>Este leitor entende o arquivo? (pela extensão e/ou pelo conteúdo)</summary>
    bool CanParse(string fileName, byte[] content);

    /// <summary>Lê as transações. Arquivo ilegível lança BusinessRuleException com mensagem para o usuário.</summary>
    IReadOnlyList<ParsedTransaction> Parse(byte[] content);
}
