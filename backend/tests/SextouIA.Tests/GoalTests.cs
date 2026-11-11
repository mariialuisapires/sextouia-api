using SextouIA.Application.Common;
using SextouIA.Application.Goals;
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
    private static readonly Guid Maria = Guid.NewGuid();
    private readonly FakeGoals _goals = new();
    private readonly GoalService _service;

    public GoalServiceTests()
    {
        _service = new GoalService(_goals, new FixedDate(new DateOnly(2026, 11, 11)));
    }

    private static GoalRequest Notebook(decimal alvo = 4000m, DateOnly? prazo = null, string? emoji = "💻") => new()
    {
        Title = "  Notebook novo  ",
        TargetAmount = alvo,
        Deadline = prazo,
        Emoji = emoji,
    };

    [Fact]
    public async Task Create_ComecaAtivaEZerada()
    {
        var meta = await _service.CreateAsync(Maria, Notebook());

        Assert.Equal("Notebook novo", meta.Title);
        Assert.Equal(0m, meta.CurrentAmount);
        Assert.Equal(GoalStatus.Active, meta.Status);
        Assert.Equal("💻", meta.Emoji);
    }

    [Fact]
    public async Task Create_SemEmoji_UsaOPadrao()
    {
        var meta = await _service.CreateAsync(Maria, Notebook(emoji: null));

        Assert.Equal("🎯", meta.Emoji);
    }

    [Fact]
    public async Task Create_PrazoNoPassado_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.CreateAsync(Maria, Notebook(prazo: new DateOnly(2026, 11, 10))));
    }

    [Fact]
    public async Task Deposit_AteOAlvo_ConcluiEMostra100PorCento()
    {
        var meta = await _service.CreateAsync(Maria, Notebook(alvo: 350m));
        await _service.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 200m });

        var concluida = await _service.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 150m });

        Assert.Equal(GoalStatus.Completed, concluida.Status);
        Assert.Equal(100m, concluida.Percent);
        Assert.NotNull(concluida.CompletedAt);
    }

    [Fact]
    public async Task Deposit_AcimaDoQueFalta_ExplicaQuantoFalta()
    {
        var meta = await _service.CreateAsync(Maria, Notebook(alvo: 350m));

        var erro = await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _service.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 400m }));
        Assert.Contains("350,00", erro.Message);
    }

    [Fact]
    public async Task Deposit_MetaDeOutroUsuario_LancaNotFound()
    {
        var meta = await _service.CreateAsync(Maria, Notebook());

        await Assert.ThrowsAsync<NotFoundException>(() =>
            _service.DepositAsync(Guid.NewGuid(), meta.Id, new DepositRequest { Amount = 10m }));
    }

    [Fact]
    public async Task Update_AlvoAbaixoDoGuardado_LancaBusinessRule()
    {
        var meta = await _service.CreateAsync(Maria, Notebook(alvo: 1000m));
        await _service.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 800m });

        await Assert.ThrowsAsync<BusinessRuleException>(() => _service.UpdateAsync(Maria, meta.Id, Notebook(alvo: 500m)));
    }

    private sealed class FixedDate(DateOnly today) : IDateProvider
    {
        public DateOnly Today => today;
        public DateTime UtcNow => new(2026, 11, 11, 15, 0, 0);
    }

    private sealed class FakeGoals : IGoalRepository
    {
        private readonly List<Goal> _items = [];

        public Task<Goal?> GetAsync(Guid userId, Guid id, CancellationToken ct = default) =>
            Task.FromResult(_items.FirstOrDefault(g => g.Id == id && g.UserId == userId));

        public Task<IReadOnlyList<Goal>> ListAsync(Guid userId, GoalStatus? status, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Goal>>(_items.Where(g => g.UserId == userId && (status == null || g.Status == status)).ToList());

        public Task AddAsync(Goal goal, CancellationToken ct = default)
        {
            _items.Add(goal);
            return Task.CompletedTask;
        }

        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}
