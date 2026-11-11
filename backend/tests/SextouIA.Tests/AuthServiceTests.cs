using SextouIA.Application.Auth;
using SextouIA.Application.Common;
using SextouIA.Application.Users;
using SextouIA.Domain.Entities;
using SextouIA.Infrastructure.Auth;

namespace SextouIA.Tests;

public class AuthServiceTests
{
    private sealed class InMemoryUserRepository : IUserRepository
    {
        public List<User> Users { get; } = [];

        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Id == id));

        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.FirstOrDefault(u => u.Email == email));

        public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken = default) =>
            Task.FromResult(Users.Any(u => u.Email == email));

        public Task AddAsync(User user, CancellationToken cancellationToken = default)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class FakeTokenService : ITokenService
    {
        public AuthToken Generate(User user) => new($"token-{user.Id}", DateTime.UtcNow.AddHours(1));
    }

    private readonly InMemoryUserRepository _users = new();
    private readonly AuthService _service;

    public AuthServiceTests()
    {
        // Hasher real (BCrypt) para os testes cobrirem também o hash e a verificação de senha.
        _service = new AuthService(_users, new BcryptPasswordHasher(), new FakeTokenService());
    }

    private static RegisterRequest Maria(string email = "maria@exemplo.com") => new()
    {
        Name = "  Maria  ",
        Email = email,
        Password = "senha-segura",
        WeeklyIncome = 350m,
    };

    [Fact]
    public async Task Register_SalvaEmailNormalizadoESenhaComHash()
    {
        var response = await _service.RegisterAsync(Maria("  Maria@Exemplo.COM "));

        var user = Assert.Single(_users.Users);
        Assert.Equal("maria@exemplo.com", user.Email);
        Assert.Equal("Maria", user.Name);
        Assert.NotEqual("senha-segura", user.PasswordHash);
        Assert.StartsWith("$2", user.PasswordHash); // formato BCrypt
        Assert.Equal($"token-{user.Id}", response.Token);
        Assert.Equal(350m, response.User.WeeklyIncome);
    }

    [Fact]
    public async Task Register_EmailJaCadastrado_LancaConflict()
    {
        await _service.RegisterAsync(Maria());

        await Assert.ThrowsAsync<ConflictException>(() => _service.RegisterAsync(Maria("MARIA@exemplo.com")));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public async Task Register_RendaSemanalNaoPositiva_LancaBusinessRule(decimal renda)
    {
        var request = Maria() with { WeeklyIncome = renda };

        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.RegisterAsync(request));
        Assert.Empty(_users.Users);
    }

    [Fact]
    public async Task Login_CredenciaisCorretas_DevolveToken()
    {
        await _service.RegisterAsync(Maria());

        var response = await _service.LoginAsync(new LoginRequest { Email = "MARIA@exemplo.com", Password = "senha-segura" });

        Assert.Equal("maria@exemplo.com", response.User.Email);
        Assert.False(string.IsNullOrEmpty(response.Token));
    }

    [Fact]
    public async Task Login_SenhaErrada_LancaUnauthorized()
    {
        await _service.RegisterAsync(Maria());

        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            _service.LoginAsync(new LoginRequest { Email = "maria@exemplo.com", Password = "senha-errada" }));
    }

    [Fact]
    public async Task Login_EmailInexistente_LancaUnauthorized()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() =>
            _service.LoginAsync(new LoginRequest { Email = "ninguem@exemplo.com", Password = "qualquer-coisa" }));
    }
}
