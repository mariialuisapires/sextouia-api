using SextouIA.Application.Common;

namespace SextouIA.Application.Users;

public class UserService(IUserRepository users, IUserBudgetUpdater budgets)
{
    public async Task<UserDto> GetMeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            throw new NotFoundException("Usuário não encontrado.");
        }

        return UserDto.From(user);
    }

    /// <summary>Atualiza nome e renda semanal. A renda vale a partir da semana atual (as encerradas não mudam).</summary>
    public async Task<UserDto> UpdateMeAsync(Guid userId, UpdateMeRequest request, CancellationToken cancellationToken = default)
    {
        if (request.WeeklyIncome <= 0) throw new BusinessRuleException("A renda semanal deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Informe seu nome.");

        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || !user.IsActive) throw new NotFoundException("Usuário não encontrado.");

        var incomeChanged = user.WeeklyIncome != request.WeeklyIncome;
        user.Name = request.Name.Trim();
        user.WeeklyIncome = request.WeeklyIncome;
        await users.SaveChangesAsync(cancellationToken);

        if (incomeChanged) await budgets.ApplyIncomeToCurrentWeekAsync(userId, request.WeeklyIncome, cancellationToken);
        return UserDto.From(user);
    }
}

/// <summary>Leva a nova renda para o orçamento da semana atual (implementado pelo BudgetService).</summary>
public interface IUserBudgetUpdater
{
    Task ApplyIncomeToCurrentWeekAsync(Guid userId, decimal weeklyIncome, CancellationToken cancellationToken = default);
}
