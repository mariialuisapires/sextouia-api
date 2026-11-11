using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SextouIA.API.Auth;

public static class ClaimsPrincipalExtensions
{
    /// <summary>Id do usuário logado, lido do claim "sub" do JWT.</summary>
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var sub = user.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(sub, out var id)
            ? id
            : throw new InvalidOperationException("Token sem o claim 'sub' com o id do usuário.");
    }
}
