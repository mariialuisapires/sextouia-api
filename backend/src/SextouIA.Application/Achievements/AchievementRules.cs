using System.Globalization;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Achievements;

/// <summary>Uma semana encerrada, para as regras de sequência e economia.</summary>
public record ClosedWeek(DateOnly WeekStart, decimal TotalBudget, decimal TotalSpent)
{
    public bool WithinBudget => TotalSpent <= TotalBudget;
    public decimal Saved => Math.Max(TotalBudget - TotalSpent, 0);
}

public record CompletedGoal(string Title, string Emoji, DateTime CompletedAt);

/// <summary>Os números do usuário que as regras olham. Montado pelo AchievementService.</summary>
public record AchievementStats(
    IReadOnlyList<ClosedWeek> ClosedWeeks,
    int TransactionCount,
    int UncategorizedCount,
    int ImportedCount,
    int GoalsCreated,
    IReadOnlyList<CompletedGoal> CompletedGoals,
    decimal SavedInGoals,
    int ReadTips);

/// <summary>Uma conquista do catálogo, já avaliada.</summary>
/// <param name="Description">Texto mostrado; nas desbloqueadas pode ser personalizado (nome da meta).</param>
/// <param name="Progress">Para as bloqueadas mensuráveis, ex.: "2 de 4 semanas".</param>
public record AchievementEvaluation(
    string Title,
    string Description,
    string Icon,
    AchievementType Type,
    bool Achieved,
    string? Progress);

/// <summary>
/// As 12 conquistas do protótipo (tela Conquistas), com as regras de cada uma.
/// Função pura: recebe os números e diz o que foi conquistado; quem grava é o AchievementService.
/// </summary>
public static class AchievementRules
{
    public const string Master = "Mestre Financeiro";
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static string Money(decimal v) => v.ToString("C0", PtBr);

    /// <summary>Títulos na ordem de exibição. O título é a identidade da conquista no banco.</summary>
    public static readonly IReadOnlyList<string> Catalog =
    [
        "Semana no controle", "Primeiro extrato", "Focado", "Meta cumprida!",
        "Streak 4 semanas", "Poupador", "Conselheiro", "Tudo em ordem",
        "3 metas cumpridas", "Investidor", "Streak 12 semanas", Master,
    ];

    public static IReadOnlyList<AchievementEvaluation> Evaluate(AchievementStats s, IReadOnlySet<string> alreadyUnlocked)
    {
        var streak = LongestStreak(s.ClosedWeeks);
        var savedFromWeeks = s.ClosedWeeks.Sum(w => w.Saved);
        var firstCompleted = s.CompletedGoals.OrderBy(g => g.CompletedAt).FirstOrDefault();

        var list = new List<AchievementEvaluation>
        {
            new("Semana no controle", "Não ultrapassou o orçamento", "🔥", AchievementType.Streak,
                s.ClosedWeeks.Any(w => w.WithinBudget), null),

            new("Primeiro extrato", "Importou seu 1º extrato", "📊", AchievementType.Milestone,
                s.ImportedCount > 0, null),

            new("Focado", "Criou sua primeira meta", "🎯", AchievementType.Goal,
                s.GoalsCreated > 0, null),

            new("Meta cumprida!",
                firstCompleted is null ? "Complete uma meta" : $"Completou a meta \"{firstCompleted.Title}\"",
                firstCompleted?.Emoji ?? "🎉", AchievementType.Goal,
                firstCompleted is not null, null),

            new("Streak 4 semanas", "4 semanas seguidas sem estourar", "🔥🔥", AchievementType.Streak,
                streak >= 4, $"{Math.Min(streak, 4)} de 4 semanas"),

            new("Poupador", "Economize R$ 500 no total", "💰", AchievementType.Saving,
                savedFromWeeks >= 500, $"{Money(Math.Min(savedFromWeeks, 500))} de R$ 500"),

            new("Conselheiro", "Leia 10 dicas da IA", "🧠", AchievementType.Milestone,
                s.ReadTips >= 10, $"{Math.Min(s.ReadTips, 10)} de 10 dicas"),

            new("Tudo em ordem", "Nenhuma transação sem categoria", "⚡", AchievementType.Milestone,
                s.TransactionCount >= 10 && s.UncategorizedCount == 0,
                s.TransactionCount < 10 ? $"{s.TransactionCount} de 10 transações" : $"{s.UncategorizedCount} sem categoria"),

            new("3 metas cumpridas", "Complete 3 metas", "🏆", AchievementType.Goal,
                s.CompletedGoals.Count >= 3, $"{Math.Min(s.CompletedGoals.Count, 3)} de 3 metas"),

            new("Investidor", "Guarde R$ 1.000 em metas", "📈", AchievementType.Saving,
                s.SavedInGoals >= 1000, $"{Money(Math.Min(s.SavedInGoals, 1000))} de R$ 1.000"),

            new("Streak 12 semanas", "3 meses no controle!", "🌟", AchievementType.Streak,
                streak >= 12, $"{Math.Min(streak, 12)} de 12 semanas"),
        };

        // Uma conquista desbloqueada não se perde (ex.: a meta concluída foi apagada depois).
        list = list.Select(a => alreadyUnlocked.Contains(a.Title) ? a with { Achieved = true } : a).ToList();

        var others = list.Count(a => a.Achieved);
        list.Add(new(Master, "Desbloqueie todas", "👑", AchievementType.Milestone,
            others == list.Count || alreadyUnlocked.Contains(Master), $"{others} de {list.Count} conquistas"));

        return list;
    }

    /// <summary>Maior sequência de semanas seguidas (segunda a segunda) sem estourar o orçamento.</summary>
    public static int LongestStreak(IReadOnlyList<ClosedWeek> weeks)
    {
        int best = 0, current = 0;
        DateOnly? previous = null;
        foreach (var w in weeks.OrderBy(w => w.WeekStart))
        {
            var consecutive = previous is { } p && w.WeekStart == p.AddDays(7);
            current = w.WithinBudget ? (consecutive ? current + 1 : 1) : 0;
            best = Math.Max(best, current);
            previous = w.WeekStart;
        }
        return best;
    }
}
