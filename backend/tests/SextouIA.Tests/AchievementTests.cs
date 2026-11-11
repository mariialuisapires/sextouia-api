using SextouIA.Application.Achievements;
using SextouIA.Application.Categories;
using SextouIA.Application.Common;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Application.Users;
using SextouIA.Domain.Enums;

namespace SextouIA.Tests;

public class AchievementRulesTests
{
    private static readonly DateOnly Semana1 = new(2026, 10, 12);

    private static ClosedWeek W(int index, decimal gasto, decimal orcamento = 500m) =>
        new(Semana1.AddDays(7 * index), orcamento, gasto);

    private static AchievementStats Stats(
        IReadOnlyList<ClosedWeek>? weeks = null, int transactions = 0, int uncategorized = 0, int imported = 0,
        int goalsCreated = 0, IReadOnlyList<CompletedGoal>? completed = null, decimal savedInGoals = 0, int readTips = 0) =>
        new(weeks ?? [], transactions, uncategorized, imported, goalsCreated, completed ?? [], savedInGoals, readTips);

    private static AchievementEvaluation Get(IReadOnlyList<AchievementEvaluation> list, string title) =>
        list.Single(a => a.Title == title);

    [Fact]
    public void Catalogo_TemAs12ConquistasDoPrototipo()
    {
        var list = AchievementRules.Evaluate(Stats(), new HashSet<string>());

        Assert.Equal(12, list.Count);
        Assert.Equal(AchievementRules.Catalog, list.Select(a => a.Title));
        Assert.All(list, a => Assert.False(a.Achieved));
    }

    [Fact]
    public void LongestStreak_ContaSemanasSeguidasSemEstourar()
    {
        Assert.Equal(3, AchievementRules.LongestStreak([W(0, 100), W(1, 200), W(2, 500)])); // 500 de 500 ainda vale
        Assert.Equal(2, AchievementRules.LongestStreak([W(0, 100), W(1, 600), W(2, 100), W(3, 100)])); // estouro zera
        Assert.Equal(1, AchievementRules.LongestStreak([W(0, 100), W(2, 100)])); // semana faltando quebra
        Assert.Equal(0, AchievementRules.LongestStreak([W(0, 900)]));
    }

    [Fact]
    public void Streak4Semanas_MostraProgressoAteDesbloquear()
    {
        var tres = AchievementRules.Evaluate(Stats(weeks: [W(0, 1), W(1, 1), W(2, 1)]), new HashSet<string>());
        var quatro = AchievementRules.Evaluate(Stats(weeks: [W(0, 1), W(1, 1), W(2, 1), W(3, 1)]), new HashSet<string>());

        Assert.False(Get(tres, "Streak 4 semanas").Achieved);
        Assert.Equal("3 de 4 semanas", Get(tres, "Streak 4 semanas").Progress);
        Assert.True(Get(quatro, "Streak 4 semanas").Achieved);
        Assert.True(Get(quatro, "Semana no controle").Achieved);
    }

    [Fact]
    public void Poupador_SomaOQueSobrouNasSemanasEncerradas()
    {
        // Sobras: 300 + 0 (estourou, não desconta) + 200 = 500.
        var list = AchievementRules.Evaluate(Stats(weeks: [W(0, 200), W(1, 700), W(2, 300)]), new HashSet<string>());

        Assert.True(Get(list, "Poupador").Achieved);
    }

    [Fact]
    public void TudoEmOrdem_PrecisaDe10TransacoesENenhumaPendente()
    {
        Assert.False(Get(AchievementRules.Evaluate(Stats(transactions: 9), new HashSet<string>()), "Tudo em ordem").Achieved);
        Assert.False(Get(AchievementRules.Evaluate(Stats(transactions: 20, uncategorized: 1), new HashSet<string>()), "Tudo em ordem").Achieved);
        Assert.True(Get(AchievementRules.Evaluate(Stats(transactions: 10), new HashSet<string>()), "Tudo em ordem").Achieved);
    }

    [Fact]
    public void MetaCumprida_UsaONomeEOEmojiDaPrimeiraMetaConcluida()
    {
        var list = AchievementRules.Evaluate(Stats(completed:
        [
            new CompletedGoal("Notebook", "💻", new DateTime(2026, 11, 1)),
            new CompletedGoal("Fone", "🎧", new DateTime(2026, 8, 1)),
        ]), new HashSet<string>());

        var meta = Get(list, "Meta cumprida!");
        Assert.True(meta.Achieved);
        Assert.Equal("Completou a meta \"Fone\"", meta.Description);
        Assert.Equal("🎧", meta.Icon);
        Assert.False(Get(list, "3 metas cumpridas").Achieved);
    }

    [Fact]
    public void ConquistaJaDesbloqueada_NaoSePerde()
    {
        // A meta concluída foi apagada, mas a conquista continua.
        var list = AchievementRules.Evaluate(Stats(), new HashSet<string> { "Meta cumprida!" });

        Assert.True(Get(list, "Meta cumprida!").Achieved);
    }

    [Fact]
    public void MestreFinanceiro_SoComTodasAsOutras()
    {
        var quase = AchievementRules.Catalog.Where(t => t != AchievementRules.Master && t != "Investidor").ToHashSet();
        var todas = AchievementRules.Catalog.Where(t => t != AchievementRules.Master).ToHashSet();

        Assert.False(Get(AchievementRules.Evaluate(Stats(), quase), AchievementRules.Master).Achieved);
        Assert.True(Get(AchievementRules.Evaluate(Stats(), todas), AchievementRules.Master).Achieved);
    }
}

public class AchievementServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11);
    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;

    [Fact]
    public async Task Evaluate_DesbloqueiaGravaUmaVezEAvisaSoNaPrimeira()
    {
        var meta = await _app.GoalService.CreateAsync(Maria, new GoalRequest { Title = "Fone", TargetAmount = 50m, Emoji = "🎧" });
        await _app.GoalService.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 50m });

        var primeira = await _app.AchievementService.EvaluateAsync(Maria);
        var segunda = await _app.AchievementService.EvaluateAsync(Maria);

        Assert.Contains("Focado", primeira.NewlyUnlocked);
        Assert.Contains("Meta cumprida!", primeira.NewlyUnlocked);
        Assert.Empty(segunda.NewlyUnlocked);
        Assert.Equal(2, _app.Achievements.Items.Count);
        Assert.Equal(12, segunda.Total);
        Assert.Equal(2, segunda.Unlocked);

        var cumprida = segunda.Items.Single(i => i.Title == "Meta cumprida!");
        Assert.Equal("Completou a meta \"Fone\"", cumprida.Description);
        Assert.Equal("🎧", cumprida.Icon);
        Assert.NotNull(cumprida.UnlockedAt);
    }

    [Fact]
    public async Task Evaluate_PrimeiroExtrato()
    {
        var csv = System.Text.Encoding.UTF8.GetBytes("Data,Valor,Descrição\n10/11/2026,-10.00,CAFE");
        await _app.ImportService.ImportAsync(Maria, "a.csv", csv, false);

        var result = await _app.AchievementService.EvaluateAsync(Maria);

        Assert.Contains("Primeiro extrato", result.NewlyUnlocked);
    }
}

public class ProfileTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11);
    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;

    [Fact]
    public async Task UpdateMe_NovaRendaValeParaASemanaAtualENaoParaAsPassadas()
    {
        var atual = await _app.BudgetService.GetCurrentAsync(Maria);                                  // 500
        var passada = await _app.BudgetService.GetOrCreateForDateAsync(Maria, new DateOnly(2026, 11, 3)); // 500

        var user = await _app.UserService.UpdateMeAsync(Maria, new UpdateMeRequest { Name = " Maria P. ", WeeklyIncome = 650m });

        Assert.Equal("Maria P.", user.Name);
        Assert.Equal(650m, user.WeeklyIncome);
        Assert.Equal(650m, _app.Budgets.Items.Single(b => b.Id == atual.Id).TotalBudget);
        Assert.Equal(500m, _app.Budgets.Items.Single(b => b.Id == passada.Id).TotalBudget);
    }

    [Fact]
    public async Task UpdateMe_RendaZero_LancaBusinessRule()
    {
        await Assert.ThrowsAsync<BusinessRuleException>(() =>
            _app.UserService.UpdateMeAsync(Maria, new UpdateMeRequest { Name = "Maria", WeeklyIncome = 0 }));
    }

    [Fact]
    public async Task CriarCategoria_PersonalizadaFicaVisivelSoParaOUsuario()
    {
        var criada = await _app.CategoryService.CreateAsync(Maria, new CategoryRequest { Name = " Academia ", Icon = "🏋️", Color = "#ec4899" });

        Assert.Equal("Academia", criada.Name);
        Assert.Equal("#EC4899", criada.Color);
        Assert.False(criada.IsDefault);
        Assert.Contains(await _app.CategoryService.ListAsync(Maria), c => c.Name == "Academia");
        Assert.DoesNotContain(await _app.CategoryService.ListAsync(Guid.NewGuid()), c => c.Name == "Academia");
    }

    [Fact]
    public async Task CriarCategoria_ComNomeDeUmaPadrao_LancaConflict()
    {
        await Assert.ThrowsAsync<ConflictException>(() =>
            _app.CategoryService.CreateAsync(Maria, new CategoryRequest { Name = "alimentação" }));
    }

    [Fact]
    public async Task CategoriaPersonalizada_PodeSerUsadaNasTransacoes()
    {
        var academia = await _app.CategoryService.CreateAsync(Maria, new CategoryRequest { Name = "Academia" });

        var t = await _app.TransactionService.CreateAsync(Maria, new TransactionRequest
        {
            Description = "Mensalidade", Amount = 99m, Date = Hoje, Type = TransactionType.Expense, CategoryId = academia.Id,
        });

        Assert.Equal("Academia", t.Category!.Name);
    }
}

public class UserServiceTests
{
    private readonly TestApp _app = new(new DateOnly(2026, 11, 11));

    [Fact]
    public async Task GetMe_DevolveOsDadosDoUsuario()
    {
        var me = await _app.UserService.GetMeAsync(_app.UserId);

        Assert.Equal("Maria Pires", me.Name);
        Assert.Equal(500m, me.WeeklyIncome);
    }

    [Fact]
    public async Task GetMe_UsuarioInexistente_LancaNotFound()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _app.UserService.GetMeAsync(Guid.NewGuid()));
    }
}

public class LLMServiceSemChaveTests
{
    // Modo em que o app roda enquanto a IA está desligada: sem AI:ApiKey, nada é enviado à Anthropic.
    private readonly SextouIA.Infrastructure.AI.LLMService _llm = new(
        new SextouIA.Infrastructure.AI.AIOptions { ApiKey = null },
        Microsoft.Extensions.Logging.Abstractions.NullLogger<SextouIA.Infrastructure.AI.LLMService>.Instance);

    [Fact]
    public void SemChave_NaoEstaConfigurado()
    {
        Assert.False(_llm.IsConfigured);
    }

    [Fact]
    public async Task SemChave_ChamadasLancamAIUnavailable()
    {
        var item = new SextouIA.Application.Categorization.CategorizationItem(Guid.NewGuid(), "IFOOD", TransactionType.Expense);

        await Assert.ThrowsAsync<SextouIA.Application.AI.AIUnavailableException>(() =>
            _llm.CategorizeAsync([item], ["Alimentação"]));
    }
}
