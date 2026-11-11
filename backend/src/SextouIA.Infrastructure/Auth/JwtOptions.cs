namespace SextouIA.Infrastructure.Auth;

/// <summary>Seção "Jwt" da configuração. A Key vem dos user-secrets (dev) ou da variável Jwt__Key (Render).</summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public int ExpirationMinutes { get; set; } = 60 * 24 * 7;
}
