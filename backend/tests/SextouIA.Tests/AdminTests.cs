using SextouIA.Application.Admin;
using SextouIA.Application.Auth;
using SextouIA.Application.Common;
using SextouIA.Application.Users;
using SextouIA.Domain.Entities;

namespace SextouIA.Tests;

public class AdminServiceTests
{
    private static User NewUser(string name, string email) =>
        new() { Id = Guid.NewGuid(), Name = name, Email = email, PasswordHash = "hash-antigo", WeeklyIncome = 600m };

    private readonly User _admin = NewUser("Maria", "maria@exemplo.com");
    private readonly User _ana = NewUser("Ana", "ana@exemplo.com");
    private readonly AdminFakes _fakes;
    private readonly AdminService _service;

    public AdminServiceTests()
    {
        _fakes = new AdminFakes(_admin, _ana);
        _service = new AdminService(_fakes, _fakes, new PrefixHasher(), _fakes);
    }

    [Fact]
    public async Task Excluir_ApagaAConta()
    {
        await _service.DeleteAsync(_admin.Id, _ana.Id);

        Assert.DoesNotContain(_ana, _fakes.Users);
    }

    [Fact]
    public async Task Excluir_APropriaConta_EBloqueado()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.DeleteAsync(_admin.Id, _admin.Id));
        Assert.Contains(_admin, _fakes.Users);
    }

    [Fact]
    public async Task Desativar_APropriaConta_EBloqueado()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetActiveAsync(_admin.Id, _admin.Id, new AdminSetActiveRequest { IsActive = false }));
        Assert.True(_admin.IsActive);
    }

    [Fact]
    public async Task DesativarEReativar_OutraConta()
    {
        var off = await _service.SetActiveAsync(_admin.Id, _ana.Id, new AdminSetActiveRequest { IsActive = false });
        Assert.False(off.IsActive);

        var on = await _service.SetActiveAsync(_admin.Id, _ana.Id, new AdminSetActiveRequest { IsActive = true });
        Assert.True(on.IsActive);
    }

    [Fact]
    public async Task TrocarSenha_GravaOHashDaNovaSenha()
    {
        await _service.SetPasswordAsync(_ana.Id, new AdminSetPasswordRequest { Password = "nova-senha-123" });

        Assert.Equal("hash:nova-senha-123", _ana.PasswordHash);
    }

    [Fact]
    public async Task TrocarSenha_Curta_ERecusada()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.SetPasswordAsync(_ana.Id, new AdminSetPasswordRequest { Password = "curta" }));
        Assert.Equal("hash-antigo", _ana.PasswordHash);
    }

    [Fact]
    public async Task Editar_ComEmailDeOutraConta_DaConflito()
    {
        var request = new AdminUpdateUserRequest { Name = "Ana", Email = " MARIA@exemplo.com ", WeeklyIncome = 600m };

        await Assert.ThrowsAsync<ConflictException>(() => _service.UpdateAsync(_ana.Id, request));
        Assert.Equal("ana@exemplo.com", _ana.Email);
    }

    [Fact]
    public async Task Editar_NormalizaEmail_ELevaARendaParaASemanaAtual()
    {
        var request = new AdminUpdateUserRequest { Name = " Ana Souza ", Email = " Ana.Souza@Exemplo.com ", WeeklyIncome = 750m };

        var result = await _service.UpdateAsync(_ana.Id, request);

        Assert.Equal("Ana Souza", result.Name);
        Assert.Equal("ana.souza@exemplo.com", result.Email);
        Assert.Equal(750m, result.WeeklyIncome);
        Assert.Equal((_ana.Id, 750m), Assert.Single(_fakes.IncomeUpdates));
    }

    [Fact]
    public async Task Editar_SemMudarRenda_NaoMexeNoOrcamento()
    {
        await _service.UpdateAsync(_ana.Id, new AdminUpdateUserRequest { Name = "Ana B.", Email = "ana@exemplo.com", WeeklyIncome = 600m });

        Assert.Empty(_fakes.IncomeUpdates);
    }

    [Fact]
    public async Task ContaInexistente_DaNaoEncontrado()
    {
        var unknown = Guid.NewGuid();
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(_admin.Id, unknown));
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.SetPasswordAsync(unknown, new AdminSetPasswordRequest { Password = "nova-senha-123" }));
    }

    [Fact]
    public async Task Listar_FiltraPorNomeOuEmail()
    {
        Assert.Equal(2, (await _service.ListAsync(null)).Count);
        Assert.Equal("Ana", Assert.Single(await _service.ListAsync("  ana  ")).Name);
    }

    private sealed class PrefixHasher : IPasswordHasher
    {
        public string Hash(string password) => "hash:" + password;
        public bool Verify(string password, string hash) => hash == Hash(password);
    }

    /// <summary>Usuários, repositório admin e atualização de renda em memória.</summary>
    private sealed class AdminFakes(params User[] initial) : IUserRepository, IAdminRepository, IUserBudgetUpdater
    {
        public List<User> Users { get; } = [.. initial];
        public List<(Guid UserId, decimal Income)> IncomeUpdates { get; } = [];

        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Users.FirstOrDefault(u => u.Id == id));
        public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult(Users.FirstOrDefault(u => u.Email == email));
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) => Task.FromResult(Users.Any(u => u.Email == email));
        public Task AddAsync(User user, CancellationToken ct = default) { Users.Add(user); return Task.CompletedTask; }
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(string? search, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<AdminUserDto>>(Users
                .Where(u => search is null
                    || u.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                    || u.Email.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(Dto).ToList());

        public Task<AdminUserDto?> GetUserAsync(Guid id, CancellationToken ct = default) =>
            Task.FromResult(Users.Where(u => u.Id == id).Select(Dto).FirstOrDefault());

        public Task DeleteUserAsync(User user, CancellationToken ct = default) { Users.Remove(user); return Task.CompletedTask; }

        public Task ApplyIncomeToCurrentWeekAsync(Guid userId, decimal weeklyIncome, CancellationToken ct = default)
        {
            IncomeUpdates.Add((userId, weeklyIncome));
            return Task.CompletedTask;
        }

        private static AdminUserDto Dto(User u) =>
            new(u.Id, u.Name, u.Email, u.WeeklyIncome, u.IsActive, u.CreatedAt, 0, 0, null);
    }
}
