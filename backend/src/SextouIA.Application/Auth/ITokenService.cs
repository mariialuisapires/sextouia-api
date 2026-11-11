using SextouIA.Domain.Entities;

namespace SextouIA.Application.Auth;

public record AuthToken(string Token, DateTime ExpiresAt);

public interface ITokenService
{
    AuthToken Generate(User user);
}
