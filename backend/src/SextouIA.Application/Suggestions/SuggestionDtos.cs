using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Suggestions;

public record SuggestionItemDto(Guid Id, SuggestionType Type, string Title, string Text)
{
    public static SuggestionItemDto From(AiSuggestion s)
    {
        var parts = s.Content.Split('\n', 2);
        return parts.Length == 2
            ? new SuggestionItemDto(s.Id, s.Type, parts[0].Trim(), parts[1].Trim())
            : new SuggestionItemDto(s.Id, s.Type, "", s.Content.Trim());
    }
}

/// <summary>A análise da semana como o app mostra: destaque (card do Dashboard), insight e dicas.</summary>
/// <param name="Useful">Feedback do usuário para o lote: true, false ou null (sem resposta).</param>
public record SuggestionBatchDto(
    DateOnly WeekStart,
    DateOnly WeekEnd,
    DateTime GeneratedAt,
    decimal Confidence,
    SuggestionItemDto Headline,
    SuggestionItemDto Insight,
    IReadOnlyList<SuggestionItemDto> Tips,
    bool? Useful);

public record FeedbackRequest
{
    public bool Useful { get; init; }
}
