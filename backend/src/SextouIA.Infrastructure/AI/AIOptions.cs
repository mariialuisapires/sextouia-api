namespace SextouIA.Infrastructure.AI;

/// <summary>
/// Seção "AI" da configuração. ApiKey vem dos user-secrets (dev) ou de AI__ApiKey (Render);
/// sem ela, o app usa só as regras de palavras-chave.
/// </summary>
public class AIOptions
{
    public const string SectionName = "AI";

    public string? ApiKey { get; set; }

    /// <summary>Claude Haiku 5.5: rápido e barato para classificar e escrever dicas curtas.</summary>
    public string Model { get; set; } = "claude-haiku-5-5";

    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>Quantas transações por chamada na categorização.</summary>
    public int CategorizationBatchSize { get; set; } = 100;
}
