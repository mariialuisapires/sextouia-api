using SextouIA.Application.Budgets;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Categorization;
using SextouIA.Application.Goals;
using SextouIA.Application.Imports;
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
}

internal sealed class FakeCategories(params Category[] categories) : ICategoryRepository
{
    public IReadOnlyList<Category> Items => categories;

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

/// <summary>Monta os casos de uso com os fakes ligados entre si, como no app.</summary>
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

    public TestApp(DateOnly today, params Category[] extraCategories)
    {
        Today = today;
        var dates = new FixedDate(today);
        Categories = new FakeCategories([Alimentacao, Investimentos, .. extraCategories]);
        Transactions = new FakeTransactions(Categories);
        Goals = new FakeGoals(Transactions);
        var users = new FakeUsers(new User { Id = UserId, WeeklyIncome = 500m, IsActive = true });

        BudgetService = new BudgetService(Budgets, users, dates);
        TransactionService = new TransactionService(Transactions, Categories, Goals, BudgetService, dates);
        GoalService = new GoalService(Goals, Transactions, Categories, BudgetService, dates);
        ImportService = new ImportService(Transactions, BudgetService, dates, [new OfxParser(), new CsvStatementParser()]);
        CategorizationService = new CategorizationService(Transactions, Categories, new RuleBasedCategorizer());
    }
}
