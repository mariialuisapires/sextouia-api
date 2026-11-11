using SextouIA.Domain.Enums;

namespace SextouIA.Domain.Entities;

/// <summary>Conquista desbloqueada (tabela achievements). Só existe linha depois de desbloquear.</summary>
public class Achievement
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Identifica a conquista (UNIQUE user_id, title): é o título do catálogo.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Texto do momento do desbloqueio (ex.: "Completou a meta \"Fone\"").</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Emoji exibido no app (VARCHAR(30)).</summary>
    public string Icon { get; set; } = "🏆";

    public AchievementType Type { get; set; }
    public DateTime UnlockedAt { get; set; }
}
