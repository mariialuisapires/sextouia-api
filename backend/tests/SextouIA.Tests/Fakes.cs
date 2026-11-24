using SextouIA.Application.Achievements;
using SextouIA.Application.AI;
using SextouIA.Application.Budgets;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Categorization;
using SextouIA.Application.Goals;
using SextouIA.Application.Imports;
using SextouIA.Application.Suggestions;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Categorization;
using SextouIA.Infrastructure.Imports;

namespace SextouIA.Tests;

// Repositórios em memória compartilhados pelos testes dos casos de uso.

internal sealed class FixedDate(DateOnly today) : IDateProvider
{
    public DateOnly Today => today;
    public DateTime UtcNow => today.ToDateTime(new TimeOnly(15, 0));
}

internal sealed class FakeUsers(params User[] users) : IUserRepository
{
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(users.FirstOrDefault(u => u.Id == id));
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult<User?>(null);
    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) => Task.FromResult(false);
    public Task AddAsync(User user, CancellationToken ct = default) => Task.CompletedTask;
    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
}

internal sealed class FakeCategories(params Category[] initial) : ICategoryRepository
{
    private readonly List<Category> categories = [.. initial];
    public IReadOnlyList<Category> Items => categories;

    public Task<bool> NameTakenAsync(Guid userId, string name, CancellationToken ct = default) =>
        Task.FromResult(categories.Any(c => c.IsActive && (c.UserId == null || c.UserId == userId)
            && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)));

    public Task AddAsync(Category category, CancellationToken ct = default)
    {
        categories.Add(category);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Category>> ListAvailableAsync(Guid? userId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Category>>(categories.Where(c => c.UserId == null || c.UserId == userId).ToList());

    public Task<bool> IsAvailableAsync(Guid userId, Guid categoryId, CancellationToken ct = default) =>
        Task.FromResult(categories.Any(c => c.Id == categoryId && c.IsActive && (c.UserId == null || c.UserId == userId)));

    public Task<Category?> GetDefaultByNameAsync(string name, CancellationToken ct = default) =>
        Task.FromResult(categories.FirstOrDefault(c => c.UserId == null && c.IsActive && c.Name == name));
}

internal sealed class FakeBudgets : IBudgetRepository
{
    public List<WeeklyBudget> Items { get; } = [];

    /// <summary>Faz o papel do trigger fn_update_budget_spent: total_spent = soma das despesas da semana.</summary>
    public Func<IEnumerable<Transaction>>? Transactions { get; set; }

    public Task<WeeklyBudget?> GetByWeekAsync(Guid userId, DateOnly weekStart, CancellationToken ct = default)
    {
        var budget = Items.FirstOrDefault(b => b.UserId == userId && b.WeekStart == weekStart);
        if (budget is not null && Transactions is not null)
        {
            budget.TotalSpent = Transactions()
                .Where(t => t.WeeklyBudgetId == budget.Id && t.Type == TransactionType.Expense)
                .Sum(t => t.Amount);
        }
        return Task.FromResult(budget);
    }

    public Task<WeeklyBudget> AddOrGetExistingAsync(WeeklyBudget budget, CancellationToken ct = default)
    {
        Items.Add(budget);
        return Task.FromResult(budget);
    }

    public async Task<IReadOnlyList<WeeklyBudget>> ListAsync(Guid userId, CancellationToken ct = default)
    {
        // Relê cada semana (como o trigger deixaria total_spent no banco).
        foreach (var b in Items.Where(b => b.UserId == userId).ToList()) await GetByWeekAsync(userId, b.WeekStart, ct);
        return Items.Where(b => b.UserId == userId).OrderByDescending(b => b.WeekStart).ToList();
    }

    public Task UpdateTotalBudgetAsync(Guid budgetId, decimal totalBudget, CancellationToken ct = default)
    {
        foreach (var b in Items.Where(b => b.Id == budgetId)) b.TotalBudget = totalBudget;
        return Task.CompletedTask;
    }

    public Task CloseEndedAsync(Guid userId, DateOnly today, DateTime closedAt, CancellationToken ct = default)
    {
        foreach (var b in Items.Where(b => b.UserId == userId && b.Status == BudgetStatus.Active && b.WeekEnd < today))
        {
            b.Status = BudgetStatus.Closed;
            b.ClosedAt = closedAt;
        }
        return Task.CompletedTask;
    }
}

internal sealed class FakeTransactions(FakeCategories categories) : ITransactionRepository
{
    public List<Transaction> Items { get; } = [];

    public Task<Transaction?> GetAsync(Guid userId, Guid id, CancellationToken ct = default)
    {
        var t = Items.FirstOrDefault(x => x.Id == id && x.UserId == userId);
        if (t is not null) t.Category = categories.Items.FirstOrDefault(c => c.Id == t.CategoryId);
        return Task.FromResult(t);
    }

    public Task<Transaction?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(x => x.Id == id && x.UserId == userId));

    public Task<IReadOnlyList<Transaction>> ListAsync(Guid userId, TransactionFilter filter, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Transaction>>(Items
            .Where(t => t.UserId == userId)
            .Where(t => filter.From is null || t.Date >= filter.From)
            .Where(t => filter.To is null || t.Date <= filter.To)
            .ToList());

    public Task AddAsync(Transaction transaction, CancellationToken ct = default)
    {
        Items.Add(transaction);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IReadOnlyList<Transaction> items, CancellationToken ct = default)
    {
        Items.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<TransactionStats> GetStatsAsync(Guid userId, CancellationToken ct = default)
    {
        var mine = Items.Where(t => t.UserId == userId).ToList();
        return Task.FromResult(new TransactionStats(mine.Count, mine.Count(t => !t.IsCategorized), mine.Count(t => t.Source != TransactionSource.Manual)));
    }

    public Task<IReadOnlyList<Transaction>> ListUncategorizedForUpdateAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Transaction>>(Items.Where(t => t.UserId == userId && !t.IsCategorized).ToList());

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task RemoveAsync(Transaction transaction, CancellationToken ct = default)
    {
        Items.Remove(transaction);
        return Task.CompletedTask;
    }
}

internal sealed class FakeGoals(FakeTransactions transactions) : IGoalRepository
{
    public List<Goal> Items { get; } = [];

    public Task<Goal?> GetAsync(Guid userId, Guid id, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(g => g.Id == id && g.UserId == userId));

    // Em memória não há concorrência: o bloqueio de linha é testado em SextouIA.IntegrationTests.
    public Task<Goal?> GetForUpdateAsync(Guid userId, Guid id, CancellationToken ct = default) => GetAsync(userId, id, ct);

    public Task<IReadOnlyList<Goal>> ListAsync(Guid userId, GoalStatus? status, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Goal>>(Items.Where(g => g.UserId == userId && (status == null || g.Status == status)).ToList());

    public Task AddAsync(Goal goal, CancellationToken ct = default)
    {
        Items.Add(goal);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task DeleteAsync(Goal goal, bool removeDeposits, CancellationToken ct = default)
    {
        if (removeDeposits) transactions.Items.RemoveAll(t => t.GoalId == goal.Id);
        else foreach (var t in transactions.Items.Where(t => t.GoalId == goal.Id)) t.GoalId = null; // ON DELETE SET NULL
        Items.Remove(goal);
        return Task.CompletedTask;
    }
}

internal sealed class FakeSuggestions : ISuggestionRepository
{
    public List<AiSuggestion> Items { get; } = [];
    private int _batch;

    public Task<IReadOnlyList<AiSuggestion>> GetLatestBatchAsync(Guid userId, Guid weeklyBudgetId, CancellationToken ct = default)
    {
        var mine = Items.Where(s => s.UserId == userId && s.WeeklyBudgetId == weeklyBudgetId).ToList();
        if (mine.Count == 0) return Task.FromResult<IReadOnlyList<AiSuggestion>>([]);
        var latest = mine.Max(s => s.CreatedAt);
        return Task.FromResult<IReadOnlyList<AiSuggestion>>(mine.Where(s => s.CreatedAt == latest).ToList());
    }

    public Task<IReadOnlyList<AiSuggestion>> GetBatchOfForUpdateAsync(Guid userId, Guid suggestionId, CancellationToken ct = default)
    {
        var one = Items.FirstOrDefault(s => s.Id == suggestionId && s.UserId == userId);
        return Task.FromResult<IReadOnlyList<AiSuggestion>>(one is null ? [] :
            Items.Where(s => s.UserId == userId && s.WeeklyBudgetId == one.WeeklyBudgetId && s.CreatedAt == one.CreatedAt).ToList());
    }

    public Task AddBatchAsync(IReadOnlyList<AiSuggestion> batch, CancellationToken ct = default)
    {
        // Como o DEFAULT CURRENT_TIMESTAMP do banco: o mesmo horário para o lote inteiro.
        var createdAt = new DateTime(2026, 11, 11, 12, 0, 0).AddMinutes(++_batch);
        foreach (var s in batch) s.CreatedAt = createdAt;
        Items.AddRange(batch);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task<int> CountReadTipsAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(Items.Count(s => s.UserId == userId && s.Type == SuggestionType.Tip && s.IsRead));
}

internal sealed class FakeAchievements : IAchievementRepository
{
    public List<Achievement> Items { get; } = [];

    public Task<IReadOnlyList<Achievement>> ListAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Achievement>>(Items.Where(a => a.UserId == userId).ToList());

    public Task AddRangeAsync(IReadOnlyList<Achievement> achievements, CancellationToken ct = default)
    {
        foreach (var a in achievements.Where(a => !Items.Any(i => i.UserId == a.UserId && i.Title == a.Title)))
        {
            a.UnlockedAt = new DateTime(2026, 11, 11, 15, 0, 0);
            Items.Add(a);
        }
        return Task.CompletedTask;
    }
}

/// <summary>IA falsa: responde o que o teste mandar, ou falha, sem chamar o Claude.</summary>
internal sealed class FakeAi : IAIService
{
    public bool IsConfigured { get; set; } = true;
    public Func<IReadOnlyList<CategorizationItem>, IReadOnlyList<AiCategorization>>? OnCategorize { get; set; }
    public Func<WeeklySnapshot, WeeklyAdvice>? OnAdvice { get; set; }
    public WeeklySnapshot? LastSnapshot { get; private set; }
    public int Calls { get; private set; }

    public Task<IReadOnlyList<AiCategorization>> CategorizeAsync(IReadOnlyList<CategorizationItem> items, IReadOnlyList<string> categoryNames, CancellationToken ct = default)
    {
        Calls++;
        if (OnCategorize is null) throw new AIUnavailableException("falha simulada");
        return Task.FromResult(OnCategorize(items));
    }

    public Task<WeeklyAdvice> GenerateWeeklyAdviceAsync(WeeklySnapshot snapshot, CancellationToken ct = default)
    {
        Calls++;
        LastSnapshot = snapshot;
        if (OnAdvice is null) throw new AIUnavailableException("falha simulada");
        return Task.FromResult(OnAdvice(snapshot));
    }
}

/// <summary>Monta os casos de uso com os fakes ligados entre si, como no app.</summary>
/// <summary>Sem banco, a "transação" só executa o trabalho.</summary>
internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public Task<T> InTransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken = default) =>
        work(cancellationToken);
}

internal sealed class TestApp
{
    public static readonly Category Alimentacao = new() { Id = Guid.NewGuid(), Name = "Alimentação", Icon = "utensils", Color = "#EF4444", IsActive = true, IsDefault = true };
    public static readonly Category Investimentos = new() { Id = Guid.NewGuid(), Name = "Investimentos", Icon = "trending-up", Color = "#059669", IsActive = true, IsDefault = true };

    public Guid UserId { get; } = Guid.NewGuid();
    public DateOnly Today { get; }
    public FakeCategories Categories { get; }
    public FakeBudgets Budgets { get; } = new();
    public FakeTransactions Transactions { get; }
    public FakeGoals Goals { get; }
    public BudgetService BudgetService { get; }
    public TransactionService TransactionService { get; }
    public GoalService GoalService { get; }
    public ImportService ImportService { get; }
    public CategorizationService CategorizationService { get; }
    public FakeAi Ai { get; } = new();
    public FakeSuggestions Suggestions { get; } = new();
    public SuggestionService SuggestionService { get; }
    public FakeUsers Users { get; }
    public FakeAchievements Achievements { get; } = new();
    public AchievementService AchievementService { get; }
    public UserService UserService { get; }
    public CategoryService CategoryService { get; }

    public TestApp(DateOnly today, params Category[] extraCategories)
    {
        Today = today;
        var dates = new FixedDate(today);
        Categories = new FakeCategories([Alimentacao, Investimentos, .. extraCategories]);
        Transactions = new FakeTransactions(Categories);
        Budgets.Transactions = () => Transactions.Items;
        Goals = new FakeGoals(Transactions);
        var users = Users = new FakeUsers(new User { Id = UserId, Name = "Maria Pires", WeeklyIncome = 500m, IsActive = true });

        BudgetService = new BudgetService(Budgets, users, dates);
        TransactionService = new TransactionService(Transactions, Categories, Goals, BudgetService, new FakeUnitOfWork(), dates);
        GoalService = new GoalService(Goals, Transactions, Categories, BudgetService, new FakeUnitOfWork(), dates);
        ImportService = new ImportService(Transactions, BudgetService, dates, [new OfxParser(), new CsvStatementParser()]);
        CategorizationService = new CategorizationService(Transactions, Categories, new RuleBasedCategorizer());
        SuggestionService = new SuggestionService(Suggestions, BudgetService, Transactions, Goals, users, Ai, dates);
        AchievementService = new AchievementService(Achievements, BudgetService, Transactions, Goals, Suggestions);
        UserService = new UserService(users, BudgetService);
        CategoryService = new CategoryService(Categories);
    }
}
