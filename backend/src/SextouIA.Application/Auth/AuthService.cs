using SextouIA.Application.Common;
using SextouIA.Application.Users;
using SextouIA.Domain.Entities;

namespace SextouIA.Application.Auth;

public class AuthService(IUserRepository users, IPasswordHasher passwordHasher, ITokenService tokenService)
{
    private const string InvalidCredentials = "E-mail ou senha inválidos.";

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        if (request.WeeklyIncome <= 0)
        {
            throw new BusinessRuleException("A renda semanal deve ser maior que zero.");
        }

        var email = NormalizeEmail(request.Email);
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            throw new ConflictException("Já existe uma conta com este e-mail.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = passwordHasher.Hash(request.Password),
            WeeklyIncome = request.WeeklyIncome,
        };
        await users.AddAsync(user, cancellationToken);

        return CreateResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByEmailAsync(NormalizeEmail(request.Email), cancellationToken);

        // Mesma mensagem para e-mail inexistente e senha errada, para não revelar quais e-mails têm conta.
        if (user is null || !user.IsActive || !passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedException(InvalidCredentials);
        }

        return CreateResponse(user);
    }

    private AuthResponse CreateResponse(User user)
    {
        var token = tokenService.Generate(user);
        return new AuthResponse(token.Token, token.ExpiresAt, UserDto.From(user));
    }

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();
}
