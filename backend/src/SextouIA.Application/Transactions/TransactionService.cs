using SextouIA.Application.Budgets;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Application.Transactions;

/// <summary>
/// CRUD de transações. Cada transação é ligada ao orçamento da semana da sua data.
/// O total_spent do orçamento é atualizado pelo trigger do banco (INSERT, UPDATE e DELETE),
/// então aqui não se soma nada: o app relê o orçamento depois de salvar.
/// </summary>
public class TransactionService(
    ITransactionRepository transactions,
    ICategoryRepository categories,
    IGoalRepository goals,
    BudgetService budgetService,
    IUnitOfWork unitOfWork,
    IDateProvider dates)
{
    public async Task<IReadOnlyList<TransactionDto>> ListAsync(Guid userId, TransactionFilter filter, CancellationToken cancellationToken = default)
    {
        var list = await transactions.ListAsync(userId, filter, cancellationToken);
        return list.Select(TransactionDto.From).ToList();
    }

    public async Task<TransactionDto> GetAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var transaction = await transactions.GetAsync(userId, id, cancellationToken)
            ?? throw new NotFoundException("Transação não encontrada.");
        return TransactionDto.From(transaction);
    }

    public async Task<TransactionDto> CreateAsync(Guid userId, TransactionRequest request, CancellationToken cancellationToken = default)
    {
        var (date, type) = await ValidateAsync(userId, request, cancellationToken);
        var budget = await budgetService.GetOrCreateForDateAsync(userId, date, cancellationToken);

        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Source = TransactionSource.Manual,
        };
        Apply(transaction, request, date, type, budget.Id);

        await transactions.AddAsync(transaction, cancellationToken);
        return await GetAsync(userId, transaction.Id, cancellationToken);
    }

    public async Task<TransactionDto> UpdateAsync(Guid userId, Guid id, TransactionRequest request, CancellationToken cancellationToken = default)
    {
        var transaction = await FindAsync(userId, id, cancellationToken);
        if (transaction.GoalId is not null)
        {
            // Editar só a despesa deixaria o valor da meta diferente do que foi descontado da semana.
            throw new BusinessRuleException(
                "Este lançamento é um aporte em meta e não pode ser editado. Para desfazer o aporte, exclua o lançamento.");
        }

        var (date, type) = await ValidateAsync(userId, request, cancellationToken);

        // Se a data mudou de semana, a transação passa para o orçamento da nova semana.
        var budget = await budgetService.GetOrCreateForDateAsync(userId, date, cancellationToken);
        Apply(transaction, request, date, type, budget.Id);

        await transactions.SaveChangesAsync(cancellationToken);
        return await GetAsync(userId, id, cancellationToken);
    }

    public async Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken = default)
    {
        var transaction = await FindAsync(userId, id, cancellationToken);
        if (transaction.GoalId is not { } goalId)
        {
            await transactions.RemoveAsync(transaction, cancellationToken);
            return;
        }

        // Excluir a despesa de um aporte desfaz o aporte na meta. A meta fica bloqueada (como no aporte),
        // e a despesa é relida depois do bloqueio: se outra requisição já a excluiu, o aporte não é desfeito duas vezes.
        await unitOfWork.InTransactionAsync(async ct =>
        {
            var goal = await goals.GetForUpdateAsync(userId, goalId, ct);
            if (await transactions.GetForUpdateAsync(userId, id, ct) is null)
                throw new NotFoundException("Transação não encontrada.");

            goal?.RevertDeposit(transaction.Amount);
            await transactions.RemoveAsync(transaction, ct); // salva meta e exclusão juntas
            return true;
        }, cancellationToken);
    }

    private async Task<Transaction> FindAsync(Guid userId, Guid id, CancellationToken cancellationToken)
    {
        // Transação de outro usuário responde como inexistente.
        return await transactions.GetForUpdateAsync(userId, id, cancellationToken)
            ?? throw new NotFoundException("Transação não encontrada.");
    }

    private async Task<(DateOnly Date, TransactionType Type)> ValidateAsync(Guid userId, TransactionRequest request, CancellationToken cancellationToken)
    {
        if (request.Amount <= 0)
            throw new BusinessRuleException("O valor deve ser maior que zero.");
        if (string.IsNullOrWhiteSpace(request.Description))
            throw new BusinessRuleException("Informe uma descrição.");
        if (request.Date is not { } date)
            throw new BusinessRuleException("Informe a data.");
        if (request.Type is not { } type)
            throw new BusinessRuleException("Informe se é despesa ou receita.");
        if (date > dates.Today)
            throw new BusinessRuleException("A data não pode estar no futuro.");

        if (request.CategoryId is { } categoryId && !await categories.IsAvailableAsync(userId, categoryId, cancellationToken))
            throw new BusinessRuleException("Categoria inválida.");

        return (date, type);
    }

    private static void Apply(Transaction transaction, TransactionRequest request, DateOnly date, TransactionType type, Guid budgetId)
    {
        transaction.Description = request.Description.Trim();
        transaction.Amount = request.Amount;
        transaction.Date = date;
        transaction.Type = type;
        // A pessoa trocou a categoria: a escolha passa a ser dela, e o motivo da IA/regra deixa de valer.
        if (transaction.CategoryId != request.CategoryId)
        {
            transaction.CategorySource = null;
            transaction.CategoryReason = null;
        }
        transaction.CategoryId = request.CategoryId;
        transaction.IsCategorized = request.CategoryId is not null;
        transaction.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        transaction.WeeklyBudgetId = budgetId;
    }
}
