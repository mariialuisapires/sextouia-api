using SextouIA.Domain.Enums;

namespace SextouIA.Application.Categorization;

/// <summary>
/// Receita tem origem, não categoria de gasto: no app, Nova Transação (modo Receita) e Categorização mostram
/// só 4 cartões, que apontam para estas categorias padrão. A IA e as regras seguem a mesma lista.
/// </summary>
public static class IncomeOrigins
{
    /// <summary>"Outra entrada" no app: PIX recebido de uma pessoa, venda, presente, reembolso.</summary>
    public const string Fallback = "Outros";

    public static readonly IReadOnlyList<string> Names = ["Salário", "Freelance", "Investimentos", Fallback];

    /// <summary>Categorias que só fazem sentido para receita (Investimentos e Outros servem para os dois tipos).</summary>
    private static readonly string[] IncomeOnly = ["Salário", "Freelance"];

    /// <summary>A categoria combina com o tipo da transação?</summary>
    public static bool Fits(string categoryName, TransactionType type) =>
        type == TransactionType.Income ? Names.Contains(categoryName) : !IncomeOnly.Contains(categoryName);
}
