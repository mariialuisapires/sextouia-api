using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.IntegrationTests;

/// <summary>
/// Aportes feitos quase ao mesmo tempo na mesma meta (por exemplo, dois toques no botão ou dois aparelhos).
/// O valor guardado na meta precisa bater com a soma das despesas de aporte e com o gasto da semana.
/// </summary>
public class GoalConcurrencyTests(PostgresFixture db) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AportesSimultaneos_ValorDaMetaBateComAsDespesasEComOOrcamento()
    {
        var userId = await db.NewUserAsync();
        var goalId = await CreateGoalAsync(userId, target: 100m);

        var results = await RunTogetherAsync(10, sp =>
            sp.GetRequiredService<GoalService>().DepositAsync(userId, goalId, new DepositRequest { Amount = 5m }));

        Assert.All(results, r => Assert.Null(r));
        var (current, deposits, spent) = await ReadTotalsAsync(userId, goalId);
        Assert.Equal(50m, deposits);
        Assert.Equal(50m, spent);
        Assert.Equal(50m, current); // sem bloqueio, só parte dos aportes ficava na meta
    }

    [Fact]
    public async Task AportesSimultaneosQuePassamDoAlvo_SoOsQueCabemSaoAceitos()
    {
        var userId = await db.NewUserAsync();
        var goalId = await CreateGoalAsync(userId, target: 10m);

        var results = await RunTogetherAsync(5, sp =>
            sp.GetRequiredService<GoalService>().DepositAsync(userId, goalId, new DepositRequest { Amount = 5m }));

        Assert.Equal(2, results.Count(r => r is null));
        Assert.Equal(3, results.Count(r => r is BusinessRuleException));
        var (current, deposits, spent) = await ReadTotalsAsync(userId, goalId);
        Assert.Equal(10m, current);
        Assert.Equal(10m, deposits);
        Assert.Equal(10m, spent);

        using var scope = db.Services.CreateScope();
        var goal = await scope.ServiceProvider.GetRequiredService<GoalService>().GetAsync(userId, goalId);
        Assert.Equal(GoalStatus.Completed, goal.Status);
    }

    [Fact]
    public async Task ExcluirOMesmoAporteDuasVezesAoMesmoTempo_DesfazUmaVezSo()
    {
        var userId = await db.NewUserAsync();
        var goalId = await CreateGoalAsync(userId, target: 100m);
        using (var scope = db.Services.CreateScope())
        {
            var goals = scope.ServiceProvider.GetRequiredService<GoalService>();
            await goals.DepositAsync(userId, goalId, new DepositRequest { Amount = 30m });
            await goals.DepositAsync(userId, goalId, new DepositRequest { Amount = 20m });
        }
        var depositId = await FirstDepositIdAsync(goalId, amount: 30m);

        var results = await RunTogetherAsync(2, async sp =>
        {
            await sp.GetRequiredService<TransactionService>().DeleteAsync(userId, depositId);
            return 0;
        });

        Assert.Equal(1, results.Count(r => r is null));
        Assert.Equal(1, results.Count(r => r is NotFoundException));
        var (current, deposits, spent) = await ReadTotalsAsync(userId, goalId);
        Assert.Equal(20m, current);
        Assert.Equal(20m, deposits);
        Assert.Equal(20m, spent);
    }

    // ---------------- apoio ----------------

    private async Task<Guid> CreateGoalAsync(Guid userId, decimal target)
    {
        using var scope = db.Services.CreateScope();
        var goal = await scope.ServiceProvider.GetRequiredService<GoalService>()
            .CreateAsync(userId, new GoalRequest { Title = "Viagem", TargetAmount = target });
        return goal.Id;
    }

    /// <summary>
    /// Dispara <paramref name="count"/> chamadas, cada uma no seu scope, liberadas juntas.
    /// Devolve, para cada chamada, a exceção que ela lançou (ou null se deu certo).
    /// </summary>
    private async Task<Exception?[]> RunTogetherAsync<T>(int count, Func<IServiceProvider, Task<T>> call)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(0, count).Select(_ => Task.Run(async () =>
        {
            using var scope = db.Services.CreateScope();
            await start.Task;
            try
            {
                await call(scope.ServiceProvider);
                return (Exception?)null;
            }
            catch (Exception ex)
            {
                return ex;
            }
        })).ToList();

        start.SetResult();
        var results = await Task.WhenAll(tasks);

        // Erro inesperado (nem regra de negócio nem "não encontrado") falha o teste com a mensagem original.
        var unexpected = results.FirstOrDefault(e => e is not null and not BusinessRuleException and not NotFoundException);
        if (unexpected is not null)
            Assert.Fail($"Erro inesperado: {unexpected.GetType().Name}: {unexpected.Message}\n{unexpected}");
        return results;
    }

    /// <summary>Lê do banco, num scope novo: valor da meta, soma das despesas de aporte e gasto da semana.</summary>
    private async Task<(decimal Current, decimal Deposits, decimal Spent)> ReadTotalsAsync(Guid userId, Guid goalId)
    {
        using var scope = db.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var current = await ctx.Goals.AsNoTracking().Where(g => g.Id == goalId).Select(g => g.CurrentAmount).SingleAsync();
        var deposits = await ctx.Transactions.AsNoTracking().Where(t => t.GoalId == goalId).SumAsync(t => t.Amount);
        var spent = await ctx.WeeklyBudgets.AsNoTracking().Where(b => b.UserId == userId).SumAsync(b => b.TotalSpent);
        return (current, deposits, spent);
    }

    private async Task<Guid> FirstDepositIdAsync(Guid goalId, decimal amount)
    {
        using var scope = db.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await ctx.Transactions.AsNoTracking()
            .Where(t => t.GoalId == goalId && t.Amount == amount)
            .Select(t => t.Id)
            .FirstAsync();
    }
}
