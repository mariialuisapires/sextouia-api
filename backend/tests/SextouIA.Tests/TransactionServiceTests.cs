using SextouIA.Application.Common;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Tests;

public class TransactionServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11); // quarta-feira
    private static readonly Category DaOutraPessoa = new() { Id = Guid.NewGuid(), Name = "Particular", IsActive = true, UserId = Guid.NewGuid() };

    private readonly TestApp _app = new(Hoje, DaOutraPessoa);
    private Guid Maria => _app.UserId;
    private TransactionService Service => _app.TransactionService;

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
        var created = await Service.CreateAsync(Maria, Despesa(categoria: TestApp.Alimentacao.Id));

        var budget = Assert.Single(_app.Budgets.Items);
        Assert.Equal(new DateOnly(2026, 11, 9), budget.WeekStart);   // segunda
        Assert.Equal(new DateOnly(2026, 11, 15), budget.WeekEnd);    // domingo
        Assert.Equal(500m, budget.TotalBudget);                      // renda semanal
        Assert.Equal(BudgetStatus.Active, budget.Status);
        Assert.Equal(budget.Id, created.WeeklyBudgetId);
        Assert.Equal("Mercado", created.Description);
        Assert.True(created.IsCategorized);
        Assert.Null(created.GoalId);
    }

    [Fact]
    public async Task Create_EmSemanaPassada_CriaOrcamentoJaEncerrado()
    {
        await Service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 3)));

        var budget = Assert.Single(_app.Budgets.Items);
        Assert.Equal(new DateOnly(2026, 11, 2), budget.WeekStart);
        Assert.Equal(BudgetStatus.Closed, budget.Status);
        Assert.NotNull(budget.ClosedAt);
    }

    [Fact]
    public async Task Create_DuasTransacoesNaMesmaSemana_UsamOMesmoOrcamento()
    {
        await Service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 9)));
        await Service.CreateAsync(Maria, Despesa(data: new DateOnly(2026, 11, 11)));

        Assert.Single(_app.Budgets.Items);
    }

    [Fact]
    public async Task Create_SemCategoria_FicaNaoCategorizada()
    {
        var created = await Service.CreateAsync(Maria, Despesa());

        Assert.False(created.IsCategorized);
        Assert.Null(created.Category);
    }

    [Fact]
    public async Task Create_DataNoFuturo_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service.CreateAsync(Maria, Despesa(data: Hoje.AddDays(1))));
        Assert.Empty(_app.Transactions.Items);
    }

    [Fact]
    public async Task Create_CategoriaDeOutroUsuario_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() => Service.CreateAsync(Maria, Despesa(categoria: DaOutraPessoa.Id)));
    }

    [Fact]
    public async Task Update_MudandoDeSemana_TrocaOOrcamento()
    {
        var created = await Service.CreateAsync(Maria, Despesa());

        var updated = await Service.UpdateAsync(Maria, created.Id, Despesa(data: new DateOnly(2026, 11, 4)));

        Assert.Equal(2, _app.Budgets.Items.Count);
        var semanaPassada = _app.Budgets.Items.Single(b => b.WeekStart == new DateOnly(2026, 11, 2));
        Assert.Equal(semanaPassada.Id, updated.WeeklyBudgetId);
    }

    [Fact]
    public async Task Get_TransacaoDeOutroUsuario_LancaNotFound()
    {
        var created = await Service.CreateAsync(Maria, Despesa());
        var outraPessoa = Guid.NewGuid();

        await Assert.ThrowsAsync<NotFoundException>(() => Service.GetAsync(outraPessoa, created.Id));
        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(outraPessoa, created.Id));
    }
}
