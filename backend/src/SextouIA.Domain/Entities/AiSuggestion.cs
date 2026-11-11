using SextouIA.Domain.Enums;

namespace SextouIA.Domain.Entities;

/// <summary>
/// Uma sugestão da análise semanal (tabela ai_suggestions). Cada geração grava um lote:
/// 1 destaque (weekly_summary ou alert), 1 insight e 3 dicas (tip), todos com o mesmo created_at.
/// </summary>
public class AiSuggestion
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid WeeklyBudgetId { get; set; }

    /// <summary>Destaque e dicas: "título\ntexto". Insight: só o texto.</summary>
    public string Content { get; set; } = string.Empty;

    public SuggestionType Type { get; set; } = SuggestionType.Tip;

    /// <summary>0 a 1 (CHECK ck_ai_suggestions_confidence).</summary>
    public decimal Confidence { get; set; }

    public bool IsRead { get; set; }
    public bool? IsUseful { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
