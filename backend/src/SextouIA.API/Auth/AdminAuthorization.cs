using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace SextouIA.API.Auth;

/// <summary>
/// Quem administra as contas pelo painel /admin. Os e-mails ficam fora do repositório:
/// user-secrets em dev ("Admin:Emails:0") e variável Admin__Emails__0 no Render. Lista vazia = painel desligado.
/// </summary>
public class AdminOptions
{
    public const string SectionName = "Admin";
    public const string Policy = "Admin";

    public string[] Emails { get; set; } = [];
}

public sealed class AdminRequirement : IAuthorizationRequirement;

/// <summary>
/// Confere o e-mail do token com a configuração a cada requisição: tirar um e-mail de Admin:Emails
/// corta o acesso na hora, sem esperar o token vencer.
/// </summary>
public sealed class AdminAuthorizationHandler(IOptionsMonitor<AdminOptions> options) : AuthorizationHandler<AdminRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        var email = context.User.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
        if (email is not null && options.CurrentValue.Emails.Any(e => string.Equals(e.Trim(), email, StringComparison.OrdinalIgnoreCase)))
        {
            context.Succeed(requirement);
        }
        return Task.CompletedTask;
    }
}
