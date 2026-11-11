using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;

namespace SextouIA.Tests;

public class GoalTests
{
    private static readonly DateTime Agora = new(2026, 11, 11, 15, 0, 0);

    private static Goal Viagem(decimal alvo = 3000m, decimal guardado = 0m) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Viagem de férias",
        TargetAmount = alvo,
        CurrentAmount = guardado,
    };

    [Fact]
    public void Deposit_SomaAoValorGuardado()
    {
        var meta = Viagem();

        meta.Deposit(1200m, Agora);

        Assert.Equal(1200m, meta.CurrentAmount);
        Assert.Equal(1800m, meta.Remaining);
        Assert.Equal(GoalStatus.Active, meta.Status);
        Assert.Null(meta.CompletedAt);
    }

    [Fact]
    public void Deposit_AtingindoOAlvo_ConcluiAMeta()
    {
        var meta = Viagem(alvo: 350m, guardado: 300m);

        meta.Deposit(50m, Agora);

        Assert.Equal(350m, meta.CurrentAmount);
        Assert.Equal(GoalStatus.Completed, meta.Status);
        Assert.Equal(Agora, meta.CompletedAt);
    }

    [Fact]
    public void Deposit_MaiorQueOQueFalta_ERecusadoSemAlterarAMeta()
    {
        var meta = Viagem(alvo: 350m, guardado: 300m);

        Assert.Throws<ArgumentOutOfRangeException>(() => meta.Deposit(60m, Agora));
        Assert.Equal(300m, meta.CurrentAmount); // current_amount <= target_amount continua valendo
        Assert.Equal(GoalStatus.Active, meta.Status);
    }

    [Fact]
    public void Deposit_EmMetaConcluida_ERecusado()
    {
        var meta = Viagem(alvo: 100m, guardado: 50m);
        meta.Deposit(50m, Agora);

        Assert.Throws<InvalidOperationException>(() => meta.Deposit(1m, Agora));
    }

    [Fact]
    public void ChangeTarget_IgualAoGuardado_ConcluiAMeta()
    {
        var meta = Viagem(alvo: 3000m, guardado: 1200m);

        meta.ChangeTarget(1200m, Agora);

        Assert.Equal(GoalStatus.Completed, meta.Status);
    }

    [Fact]
    public void ChangeTarget_MaiorEmMetaConcluida_ReabreAMeta()
    {
        var meta = Viagem(alvo: 100m, guardado: 50m);
        meta.Deposit(50m, Agora);

        meta.ChangeTarget(200m, Agora);

        Assert.Equal(GoalStatus.Active, meta.Status);
        Assert.Null(meta.CompletedAt);
    }

    // Hoje: quarta, 11/11/2026 (semana de 09/11 a 15/11).
    private static readonly DateOnly Hoje = new(2026, 11, 11);

    [Fact]
    public void SavingPlan_DivideOQueFaltaPelasSemanasAteOPrazo()
    {
        // Prazo domingo 20/12: semanas 09/11, 16/11, 23/11, 30/11, 07/12 e 14/12 = 6 semanas.
        var meta = Viagem(alvo: 3000m, guardado: 1200m);
        meta.Deadline = new DateOnly(2026, 12, 20);

        var plano = meta.GetSavingPlan(Hoje);

        Assert.NotNull(plano);
        Assert.Equal(6, plano.WeeksLeft);
        Assert.Equal(300m, plano.WeeklyAmount); // 1800 / 6
    }

    [Fact]
    public void SavingPlan_ArredondaParaCimaNoCentavo()
    {
        var meta = Viagem(alvo: 100m);
        meta.Deadline = new DateOnly(2026, 11, 29); // 3 semanas

        Assert.Equal(33.34m, meta.GetSavingPlan(Hoje)!.WeeklyAmount); // 3 × 33,34 ≥ 100
    }

    [Fact]
    public void SavingPlan_PrazoNestaSemana_PedeTudoAgora()
    {
        var meta = Viagem(alvo: 500m, guardado: 100m);
        meta.Deadline = new DateOnly(2026, 11, 15); // domingo desta semana

        var plano = meta.GetSavingPlan(Hoje)!;

        Assert.Equal(1, plano.WeeksLeft);
        Assert.Equal(400m, plano.WeeklyAmount);
    }

    [Fact]
    public void SavingPlan_PrazoVencido_NaoTemPlanoEMarcaComoPassado()
    {
        var meta = Viagem();
        meta.Deadline = new DateOnly(2026, 11, 10);

        Assert.Null(meta.GetSavingPlan(Hoje));
        Assert.True(meta.IsDeadlinePassed(Hoje));
    }

    [Fact]
    public void SavingPlan_SemPrazoOuConcluida_NaoTemPlano()
    {
        var semPrazo = Viagem();
        var concluida = Viagem(alvo: 100m, guardado: 50m);
        concluida.Deadline = new DateOnly(2026, 12, 20);
        concluida.Deposit(50m, Agora);

        Assert.Null(semPrazo.GetSavingPlan(Hoje));
        Assert.Null(concluida.GetSavingPlan(Hoje));
        Assert.False(concluida.IsDeadlinePassed(Hoje));
    }

    [Fact]
    public void ChangeTarget_MenorQueOGuardado_ERecusado()
    {
        var meta = Viagem(alvo: 3000m, guardado: 1200m);

        Assert.Throws<ArgumentOutOfRangeException>(() => meta.ChangeTarget(1000m, Agora));
        Assert.Equal(3000m, meta.TargetAmount);
    }
}

public class GoalServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11); // quarta (semana de 09/11 a 15/11)

    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;
    private GoalService Service => _app.GoalService;

    private static GoalRequest Notebook(decimal alvo = 4000m, DateOnly? prazo = null, string? emoji = "💻") => new()
    {
        Title = "  Notebook novo  ",
        TargetAmount = alvo,
        Deadline = prazo,
        Emoji = emoji,
    };

    private Task<GoalDto> Aporte(Guid metaId, decimal valor) =>
        Service.DepositAsync(Maria, metaId, new DepositRequest { Amount = valor });

    [Fact]
    public async Task Create_ComecaAtivaEZerada()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());

        Assert.Equal("Notebook novo", meta.Title);
        Assert.Equal(0m, meta.CurrentAmount);
        Assert.Equal(GoalStatus.Active, meta.Status);
        Assert.Equal("💻", meta.Emoji);
    }

    [Fact]
    public async Task Create_SemEmoji_UsaOPadrao()
    {
        var meta = await Service.CreateAsync(Maria, Notebook(emoji: null));

        Assert.Equal("🎯", meta.Emoji);
    }

    [Fact]
    public async Task Create_PrazoNoPassado_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            Service.CreateAsync(Maria, Notebook(prazo: new DateOnly(2026, 11, 10))));
    }

    [Fact]
    public async Task Deposit_CriaDespesaNaSemanaAtualLigadaAMeta()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());

        await Aporte(meta.Id, 50m);

        var despesa = Assert.Single(_app.Transactions.Items);
        Assert.Equal(TransactionType.Expense, despesa.Type);
        Assert.Equal(50m, despesa.Amount);
        Assert.Equal(Hoje, despesa.Date);
        Assert.Equal(meta.Id, despesa.GoalId);
        Assert.Equal(TestApp.Investimentos.Id, despesa.CategoryId);
        Assert.True(despesa.IsCategorized);
        Assert.Equal("Aporte na meta: Notebook novo", despesa.Description);

        var semana = Assert.Single(_app.Budgets.Items);
        Assert.Equal(new DateOnly(2026, 11, 9), semana.WeekStart);
        Assert.Equal(semana.Id, despesa.WeeklyBudgetId); // o trigger desconta do saldo da semana
    }

    [Fact]
    public async Task Deposit_AteOAlvo_ConcluiEMostra100PorCento()
    {
        var meta = await Service.CreateAsync(Maria, Notebook(alvo: 350m));
        await Aporte(meta.Id, 200m);

        var concluida = await Aporte(meta.Id, 150m);

        Assert.Equal(GoalStatus.Completed, concluida.Status);
        Assert.Equal(100m, concluida.Percent);
        Assert.NotNull(concluida.CompletedAt);
        Assert.Equal(2, _app.Transactions.Items.Count);
    }

    [Fact]
    public async Task Deposit_AcimaDoQueFalta_ExplicaQuantoFaltaENaoCriaDespesa()
    {
        var meta = await Service.CreateAsync(Maria, Notebook(alvo: 350m));

        var erro = await Assert.ThrowsAsync<BusinessRuleException>(() => Aporte(meta.Id, 400m));

        Assert.Contains("350,00", erro.Message);
        Assert.Empty(_app.Transactions.Items);
    }

    [Fact]
    public async Task Deposit_MetaDeOutroUsuario_LancaNotFound()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Service.DepositAsync(Guid.NewGuid(), meta.Id, new DepositRequest { Amount = 10m }));
    }

    [Fact]
    public async Task ExcluirDespesaDoAporte_DesfazOAporteEReabreAMeta()
    {
        var meta = await Service.CreateAsync(Maria, Notebook(alvo: 100m));
        await Aporte(meta.Id, 40m);
        await Aporte(meta.Id, 60m); // conclui
        var ultimoAporte = _app.Transactions.Items.Last();

        await _app.TransactionService.DeleteAsync(Maria, ultimoAporte.Id);

        var reaberta = await Service.GetAsync(Maria, meta.Id);
        Assert.Equal(40m, reaberta.CurrentAmount);
        Assert.Equal(GoalStatus.Active, reaberta.Status);
        Assert.Null(reaberta.CompletedAt);
    }

    [Fact]
    public async Task EditarDespesaDoAporte_ERecusado()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());
        await Aporte(meta.Id, 50m);
        var despesa = _app.Transactions.Items.Single();

        await Assert.ThrowsAsync<BusinessRuleException>(() => _app.TransactionService.UpdateAsync(Maria, despesa.Id, new TransactionRequest
        {
            Description = "Mudando o valor",
            Amount = 10m,
            Date = Hoje,
            Type = TransactionType.Expense,
        }));
        Assert.Equal(50m, (await Service.GetAsync(Maria, meta.Id)).CurrentAmount);
    }

    [Fact]
    public async Task Delete_PorPadrao_ApagaAMetaEAsDespesasDosAportes()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());
        await Aporte(meta.Id, 50m);
        await _app.TransactionService.CreateAsync(Maria, new TransactionRequest
        {
            Description = "Mercado", Amount = 20m, Date = Hoje, Type = TransactionType.Expense,
        });

        await Service.DeleteAsync(Maria, meta.Id, keepTransactions: false);

        Assert.Empty(_app.Goals.Items);
        var sobrou = Assert.Single(_app.Transactions.Items); // só o Mercado: o aporte voltou para o saldo
        Assert.Equal("Mercado", sobrou.Description);
    }

    [Fact]
    public async Task Delete_MantendoLancamentos_ViramDespesasComuns()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());
        await Aporte(meta.Id, 50m);

        await Service.DeleteAsync(Maria, meta.Id, keepTransactions: true);

        Assert.Empty(_app.Goals.Items);
        var despesa = Assert.Single(_app.Transactions.Items);
        Assert.Null(despesa.GoalId); // agora pode ser editada como qualquer despesa
        Assert.Equal(50m, despesa.Amount);
    }

    [Fact]
    public async Task Delete_MetaDeOutroUsuario_LancaNotFound()
    {
        var meta = await Service.CreateAsync(Maria, Notebook());

        await Assert.ThrowsAsync<NotFoundException>(() => Service.DeleteAsync(Guid.NewGuid(), meta.Id, keepTransactions: false));
        Assert.Single(_app.Goals.Items);
    }

    [Fact]
    public async Task Update_AlvoAbaixoDoGuardado_LancaBusinessRule()
    {
        var meta = await Service.CreateAsync(Maria, Notebook(alvo: 1000m));
        await Aporte(meta.Id, 800m);

        await Assert.ThrowsAsync<BusinessRuleException>(() => Service.UpdateAsync(Maria, meta.Id, Notebook(alvo: 500m)));
    }
}
