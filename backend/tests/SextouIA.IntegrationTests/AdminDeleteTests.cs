using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SextouIA.Application.Admin;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Persistence;

namespace SextouIA.IntegrationTests;

/// <summary>Painel admin com o banco real: o resumo de uso e a exclusão em cascata (ON DELETE CASCADE do script).</summary>
public class AdminDeleteTests(PostgresFixture db) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task ExcluirConta_ApagaTodosOsDadosDela_EMantemAsOutras()
    {
        var adminId = await db.NewUserAsync();
        var userId = await db.NewUserAsync();
        await AddDataAsync(userId);
        await AddDataAsync(adminId);

        using (var scope = db.Services.CreateScope())
        {
            var summary = Assert.Single(await scope.ServiceProvider.GetRequiredService<AdminService>().ListAsync(null), u => u.Id == userId);
            Assert.Equal(2, summary.TransactionCount); // a despesa e a despesa do aporte
            Assert.Equal(1, summary.GoalCount);
            Assert.NotNull(summary.LastActivityAt);
        }

        using (var scope = db.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AdminService>().DeleteAsync(adminId, userId);
        }

        var (users, transactions, goals, budgets) = await CountAsync(userId);
        Assert.Equal((0, 0, 0, 0), (users, transactions, goals, budgets));

        var other = await CountAsync(adminId);
        Assert.Equal((1, 2, 1, 1), other);
    }

    [Fact]
    public async Task ExcluirAPropriaConta_EBloqueado()
    {
        var adminId = await db.NewUserAsync();

        using var scope = db.Services.CreateScope();
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            scope.ServiceProvider.GetRequiredService<AdminService>().DeleteAsync(adminId, adminId));
        Assert.Equal(1, (await CountAsync(adminId)).Users);
    }

    /// <summary>Uma despesa e uma meta com um aporte (que também é uma despesa).</summary>
    private async Task AddDataAsync(Guid userId)
    {
        using var scope = db.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var today = sp.GetRequiredService<IDateProvider>().Today;
        await sp.GetRequiredService<TransactionService>().CreateAsync(userId, new TransactionRequest
        {
            Description = "Mercado",
            Amount = 40m,
            Date = today,
            Type = TransactionType.Expense,
        });
        var goals = sp.GetRequiredService<GoalService>();
        var goal = await goals.CreateAsync(userId, new GoalRequest { Title = "Viagem", TargetAmount = 500m });
        await goals.DepositAsync(userId, goal.Id, new DepositRequest { Amount = 25m });
    }

    private async Task<(int Users, int Transactions, int Goals, int Budgets)> CountAsync(Guid userId)
    {
        using var scope = db.Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return (
            await ctx.Users.CountAsync(u => u.Id == userId),
            await ctx.Transactions.CountAsync(t => t.UserId == userId),
            await ctx.Goals.CountAsync(g => g.UserId == userId),
            await ctx.WeeklyBudgets.CountAsync(b => b.UserId == userId));
    }
}
