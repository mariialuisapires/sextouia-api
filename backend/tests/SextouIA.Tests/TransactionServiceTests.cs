using SextouIA.Application.Budgets;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Tests;

public class TransactionServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11); // quarta-feira
    private static readonly Guid Maria = Guid.NewGuid();
    private static readonly Guid OutraPessoa = Guid.NewGuid();

    private static readonly Category Alimentacao = new() { Id = Guid.NewGuid(), Name = "Alimentação", IsActive = true, IsDefault = true };
    private static readonly Category DaOutraPessoa = new() { Id = Guid.NewGuid(), Name = "Particular", IsActive = true, UserId = OutraPessoa };

    private readonly FakeBudgets _budgets = new();
    private readonly FakeTransactions _transactions = new();
    private readonly TransactionService _service;

    public TransactionServiceTests()
    {
        var users = new FakeUsers(new User { Id = Maria, WeeklyIncome = 500m, IsActive = true });
        var dates = new FixedDate(Hoje);
        var budgetService = new BudgetService(_budgets, users, dates);
        _service = new TransactionService(_transactions, new FakeCategories(Alimentacao, DaOutraPessoa), budgetService, dates);
    }

    private static TransactionRequest Despesa(DateOnly? data = null, Guid? categoria = null) => new()
    {
        Description = "  Mercado  ",
        Amount = 42.5m,
        Date = data ?? Hoje,
        Type = TransactionType.Expense,
        CategoryId = categoria,
    };

    [Fact]
    public async Task Create_LigaAoOrcamentoDaSemanaDaData()
    {
        var created = await _service.CreateAsync(Maria, Despesa(categoria: Alimentacao.Id));

        var budget = Assert.Single(_budgets.Items);
        Assert.Equal(new DateOnly(2026, 11, 9), budget.WeekStart);   // segunda
        Assert.Equal(new DateOnly(2026, 11, 15), budget.WeekEnd);    // domingo
        Assert.Equal(500m, budget.TotalBudget);                      // renda semanal
        Assert.Equal(BudgetStatus.Active, budget.Status);
        Assert.Equal(budget.Id, created.WeeklyBudgetId);
        Assert.Equal("Mercado", created.Description);
        Assert.True(created.IsCategorized);
    }

    [Fact]
    public async Task Create_EmSemanaPassada_CriaOrcamentoJaEncerrado()
    {
        await _service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 3)));

        var budget = Assert.Single(_budgets.Items);
        Assert.Equal(new DateOnly(2026, 11, 2), budget.WeekStart);
        Assert.Equal(BudgetStatus.Closed, budget.Status);
        Assert.NotNull(budget.ClosedAt);
    }

    [Fact]
    public async Task Create_DuasTransacoesNaMesmaSemana_UsamOMesmoOrcamento()
    {
        await _service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 9)));
        await _service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 11)));

        Assert.Single(_budgets.Items);
    }

    [Fact]
    public async Task Create_SemCategoria_FicaNaoCategorizada()
    {
        var created = await _service.CreateAsync(Maria, Despesa());

        Assert.False(created.IsCategorized);
        Assert.Null(created.Category);
    }

    [Fact]
    public async Task Create_DataNoFuturo_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(Maria, Despesa(data: Hoje.AddDays(1))));
        Assert.Empty(_transactions.Items);
    }

    [Fact]
    public async Task Create_CategoriaDeOutroUsuario_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.CreateAsync(Maria, Despesa(categoria: DaOutraPessoa.Id)));
    }

    [Fact]
    public async Task Update_MudandoDeSemana_TrocaOOrcamento()
    {
        var created = await _service.CreateAsync(Maria, Despesa());

        var updated = await _service.UpdateAsync(Maria, created.Id, Despesa(data: new DateOnly(2026, 11, 4)));

        Assert.Equal(2, _budgets.Items.Count);
        var semanaPassada = _budgets.Items.Single(b => b.WeekStart == new DateOnly(2026, 11, 2));
        Assert.Equal(semanaPassada.Id, updated.WeeklyBudgetId);
    }

    [Fact]
    public async Task Get_TransacaoDeOutroUsuario_LancaNotFound()
    {
        var created = await _service.CreateAsync(Maria, Despesa());

        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(OutraPessoa, created.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(OutraPessoa, created.Id));
    }

    // ---------- Fakes em memória ----------

    private sealed class FixedDate(DateOnly today) : IDateProvider
    {
        public DateOnly Today => today;
        public DateTime UtcNow => new(2026, 11, 11, 15, 0, 0);
    }

    private sealed class FakeUsers(params User[] users) : IUserRepository
    {
        public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(users.FirstOrDefault(u => u.Id == id));
        public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult<User?>(null);
        public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) => Task.FromResult(false);
        public Task AddAsync(User user, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeCategories(params Category[] categories) : ICategoryRepository
    {
        public Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Category>>(categories.Where(c => c.UserId == null || c.UserId == userId).ToList());

        public Task<bool> IsAvailableAsync(Guid userId, Guid categoryId, CancellationToken ct = default) =>
            Task.FromResult(categories.Any(c => c.Id == categoryId && c.IsActive && (c.UserId == null || c.UserId == userId)));
    }

    private sealed class FakeBudgets : IBudgetRepository
    {
        public List<WeeklyBudget> Items { get; } = [];

        public Task<WeeklyBudget?> GetByWeekAsync(Guid userId, DateOnly weekStart, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(b => b.UserId == userId && b.WeekStart == weekStart));

        public Task<WeeklyBudget> AddOrGetExistingAsync(WeeklyBudget budget, CancellationToken ct = default)
        {
            Items.Add(budget);
            return Task.FromResult(budget);
        }

        public Task<IReadOnlyList<WeeklyBudget>> ListAsync(Guid userId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<WeeklyBudget>>(Items.Where(b => b.UserId == userId).ToList());

        public Task CloseEndedAsync(Guid userId, DateOnly today, DateTime closedAt, CancellationToken ct = default) => Task.CompletedTask;
    }

    private sealed class FakeTransactions : ITransactionRepository
    {
        public List<Transaction> Items { get; } = [];

        public Task<Transaction?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
        {
            var t = Items.FirstOrDefault(x => x.Id == id && x.UserId == userId);
            if (t is not null) t.Category = t.CategoryId == Alimentacao.Id ? Alimentacao : null;
            return Task.FromResult(t);
        }

        public Task<Transaction?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.Id == id && x.UserId == userId));

        public Task<IReadOnlyList<Transaction>> ListAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Transaction>>(Items.Where(t => t.UserId == userId).ToList());

        public Task AddAsync(Transaction transaction, CancellationToken ct = default)
        {
            Items.Add(transaction);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

        public Task RemoveAsync(Transaction transaction, CancellationToken ct = default)
        {
            Items.Remove(transaction);
            return Task.CompletedTask;
        }
    }
}
