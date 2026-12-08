using SextouIA.Application.Auth;
using SextouIA.Application.Common;
using SextouIA.Application.Users;

namespace SextouIA.Application.Admin;

/// <summary>
/// Casos de uso do painel admin (/admin). Quem é admin é decidido na API (Admin:Emails);
/// aqui ficam as regras: não excluir nem desativar a própria conta, e-mail único, renda nova na semana atual.
/// </summary>
public class AdminService(
    IUserRepository users,
    IAdminRepository admin,
    IPasswordHasher passwordHasher,
    IUserBudgetUpdater budgets)
{
    private const string NotFound = "Conta não encontrada.";

    public Task<IReadOnlyList<AdminUserDto>> ListAsync(string? search, CancellationToken cancellationToken = default) =>
        admin.ListUsersAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim(), cancellationToken);

    public async Task<AdminUserDto> UpdateAsync(Guid id, AdminUpdateUserRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Informe o nome.");
        if (request.WeeklyIncome <= 0) throw new BusinessRuleException("A renda semanal deve ser maior que zero.");

        var user = await users.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);

        var email = request.Email.Trim().ToLowerInvariant();
        if (email != user.Email)
        {
            var other = await users.GetByEmailAsync(email, cancellationToken);
            if (other is not null && other.Id != id) throw new ConflictException("Já existe outra conta com este e-mail.");
        }

        var incomeChanged = user.WeeklyIncome != request.WeeklyIncome;
        user.Name = request.Name.Trim();
        user.Email = email;
        user.WeeklyIncome = request.WeeklyIncome;
        await users.SaveChangesAsync(cancellationToken);

        // Mesma regra do PUT /api/users/me: a renda nova vale para a semana atual; as encerradas não mudam.
        if (incomeChanged) await budgets.ApplyIncomeToCurrentWeekAsync(id, request.WeeklyIncome, cancellationToken);

        return await admin.GetUserAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);
    }

    public async Task SetPasswordAsync(Guid id, AdminSetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (request.Password.Length < 8) throw new BusinessRuleException("A senha deve ter pelo menos 8 caracteres.");

        var user = await users.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);
        user.PasswordHash = passwordHasher.Hash(request.Password);
        await users.SaveChangesAsync(cancellationToken);
    }

    public async Task<AdminUserDto> SetActiveAsync(Guid adminId, Guid id, AdminSetActiveRequest request, CancellationToken cancellationToken = default)
    {
        if (id == adminId && !request.IsActive) throw new BusinessRuleException("Você não pode desativar a sua própria conta.");

        var user = await users.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);
        user.IsActive = request.IsActive;
        await users.SaveChangesAsync(cancellationToken);

        return await admin.GetUserAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);
    }

    public async Task DeleteAsync(Guid adminId, Guid id, CancellationToken cancellationToken = default)
    {
        if (id == adminId) throw new BusinessRuleException("Você não pode excluir a sua própria conta pelo painel.");

        var user = await users.GetByIdAsync(id, cancellationToken) ?? throw new NotFoundException(NotFound);
        await admin.DeleteUserAsync(user, cancellationToken);
    }
}
