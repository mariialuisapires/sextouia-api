using SextouIA.Application.Common;
using SextouIA.Application.Users;
using SextouIA.Domain;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Budgets;

public class BudgetService(IBudgetRepository budgets, IUserRepository users, IDateProvider dates) : IUserBudgetUpdater
{
    /// <summary>Nova renda semanal: se a semana atual já tem orçamento, ele passa a usar o novo valor.</summary>
    public async Task ApplyIncomeToCurrentWeekAsync(Guid userId, decimal weeklyIncome, CancellationToken cancellationToken = default)
    {
        var current = await budgets.GetByWeekAsync(userId, Week.StartOf(dates.Today), cancellationToken);
        if (current is not null) await budgets.UpdateTotalBudgetAsync(current.Id, weeklyIncome, cancellationToken);
    }

    /// <summary>Orçamento da semana atual; cria se ainda não existir.</summary>
    public async Task<BudgetDto> GetCurrentAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await budgets.CloseEndedAsync(userId, dates.Today, dates.UtcNow, cancellationToken);
        var budget = await GetOrCreateForDateAsync(userId, dates.Today, cancellationToken);
        return BudgetDto.From(budget);
    }

    /// <summary>Histórico de semanas, da mais recente para a mais antiga.</summary>
    public async Task<IReadOnlyList<BudgetDto>> ListAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        await budgets.CloseEndedAsync(userId, dates.Today, dates.UtcNow, cancellationToken);
        var list = await budgets.ListAsync(userId, cancellationToken);
        return list.Select(BudgetDto.From).ToList();
    }

    /// <summary>
    /// Orçamento da semana (segunda a domingo) que contém a data. Usado ao lançar transações,
    /// inclusive em semanas passadas: nesse caso o orçamento já nasce encerrado.
    /// </summary>
    public async Task<WeeklyBudget> GetOrCreateForDateAsync(Guid userId, DateOnly date, CancellationToken cancellationToken = default)
    {
        var weekStart = Week.StartOf(date);
        var existing = await budgets.GetByWeekAsync(userId, weekStart, cancellationToken);
        if (existing is not null) return existing;

        var user = await users.GetByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException("Usuário não encontrado.");

        // CHECK total_budget > 0 no banco.
        if (user.WeeklyIncome <= 0)
        {
            throw new BusinessRuleException("Cadastre sua renda semanal no Perfil para montar o orçamento da semana.");
        }

        var weekEnd = weekStart.AddDays(6);
        var ended = weekEnd < dates.Today;
        return await budgets.AddOrGetExistingAsync(new WeeklyBudget
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            WeekStart = weekStart,
            WeekEnd = weekEnd,
            TotalBudget = user.WeeklyIncome,
            Status = ended ? BudgetStatus.Closed : BudgetStatus.Active,
            ClosedAt = ended ? dates.UtcNow : null,
        }, cancellationToken);
    }
}
