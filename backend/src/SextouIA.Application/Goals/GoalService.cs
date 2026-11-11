using System.Globalization;
using SextouIA.Application.Budgets;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Goals;

public class GoalService(
    IGoalRepository goals,
    ITransactionRepository transactions,
    ICategoryRepository categories,
    BudgetService budgetService,
    IDateProvider dates)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>Categoria padrão usada na despesa gerada por um aporte.</summary>
    public const string DepositCategoryName = "Investimentos";

    public async Task<IReadOnlyList<GoalDto>> ListAsync(Guid userId, GoalStatus? status, CancellationToken cancellationToken = default)
    {
        var list = await goals.ListAsync(userId, status, cancellationToken);
        return list.Select(g => GoalDto.From(g, dates.Today)).ToList();
    }

    public async Task<GoalDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        return GoalDto.From(await FindAsync(userId, id, cancellationToken), dates.Today);
    }

    public async Task<GoalDto> CreateAsync(Guid userId, GoalRequest request, CancellationToken cancellationToken = default)
    {
        if (request.TargetAmount <= 0)
            throw new BusinessRuleException("O valor alvo deve ser maior que zero.");
        ValidateDeadline(request.Deadline, previous: null);

        var goal = new Goal
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TargetAmount = request.TargetAmount,
            Status = GoalStatus.Active,
        };
        ApplyDetails(goal, request);

        await goals.AddAsync(goal, cancellationToken);
        return GoalDto.From(goal, dates.Today);
    }

    public async Task<GoalDto> UpdateAsync(Guid userId, Guid id, GoalRequest request, CancellationToken cancellationToken = default)
    {
        var goal = await FindAsync(userId, id, cancellationToken);
        if (goal.Status == GoalStatus.Cancelled)
            throw new BusinessRuleException("Esta meta foi cancelada e não pode ser editada.");

        ValidateDeadline(request.Deadline, previous: goal.Deadline);
        ApplyDetails(goal, request);

        try
        {
            goal.ChangeTarget(request.TargetAmount, dates.UtcNow);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new BusinessRuleException(
                $"O valor alvo não pode ser menor do que o já guardado ({Money(goal.CurrentAmount)}).");
        }

        await goals.SaveChangesAsync(cancellationToken);
        return GoalDto.From(goal, dates.Today);
    }

    public async Task<GoalDto> DepositAsync(Guid userId, Guid id, DepositRequest request, CancellationToken cancellationToken = default)
    {
        var goal = await FindAsync(userId, id, cancellationToken);

        if (goal.Status != GoalStatus.Active)
            throw new BusinessRuleException(goal.Status == GoalStatus.Completed
                ? "Esta meta já foi concluída. 🎉"
                : "Esta meta foi cancelada.");
        if (request.Amount <= 0)
            throw new BusinessRuleException("O aporte deve ser maior que zero.");
        if (request.Amount > goal.Remaining)
            throw new BusinessRuleException(
                $"Faltam só {Money(goal.Remaining)} para concluir a meta. Informe um aporte de até esse valor.");

        // 1) Orçamento da semana atual. Pode criar (e salvar) o orçamento, por isso vem antes de mexer na meta.
        var budget = await budgetService.GetOrCreateForDateAsync(userId, dates.Today, cancellationToken);
        var category = await categories.GetDefaultByNameAsync(DepositCategoryName, cancellationToken);

        // 2) O aporte sai do dinheiro da semana: vira uma despesa ligada à meta (o trigger desconta do saldo).
        //    Meta e despesa usam o mesmo DbContext, então o SaveChanges do AddAsync grava as duas juntas
        //    numa única transação do banco: ou salva tudo, ou nada.
        goal.Deposit(request.Amount, dates.UtcNow);
        await transactions.AddAsync(new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            GoalId = goal.Id,
            WeeklyBudgetId = budget.Id,
            CategoryId = category?.Id,
            IsCategorized = category is not null,
            Description = $"Aporte na meta: {goal.Title}",
            Amount = request.Amount,
            Date = dates.Today,
            Type = TransactionType.Expense,
            Source = TransactionSource.Manual,
        }, cancellationToken);

        return GoalDto.From(goal, dates.Today);
    }

    /// <param name="keepTransactions">
    /// false (padrão): apaga também as despesas dos aportes, devolvendo o valor ao saldo das semanas.
    /// true: mantém essas despesas como gastos comuns.
    /// </param>
    public async Task DeleteAsync(Guid userId, Guid id, bool keepTransactions, CancellationToken cancellationToken = default)
    {
        var goal = await FindAsync(userId, id, cancellationToken);
        await goals.DeleteAsync(goal, removeDeposits: !keepTransactions, cancellationToken);
    }

    private async Task<Goal> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        return await goals.GetAsync(userId, id, cancellationToken)
            ?? throw new NotFoundException("Meta não encontrada.");
    }

    /// <summary>Prazo no passado é recusado, a não ser que seja o prazo que a meta já tinha.</summary>
    private void ValidateDeadline(DateOnly? deadline, DateOnly? previous)
    {
        if (deadline is { } d && d < dates.Today && d != previous)
            throw new BusinessRuleException("A data limite não pode estar no passado.");
    }

    private static void ApplyDetails(Goal goal, GoalRequest request)
    {
        goal.Title = request.Title.Trim();
        goal.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        goal.Deadline = request.Deadline;
        goal.Emoji = string.IsNullOrWhiteSpace(request.Emoji) ? Goal.DefaultEmoji : request.Emoji.Trim();
    }

    private static string Money(decimal value) => value.ToString("C", PtBr);
}
