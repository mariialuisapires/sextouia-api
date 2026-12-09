using Microsoft.Extensions.Logging.Abstractions;
using SextouIA.Application.AI;
using SextouIA.Application.Categorization;
using SextouIA.Application.Goals;
using SextouIA.Application.Transactions;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Categorization;

namespace SextouIA.Tests;

public class AiCategorizerTests
{
    private static readonly Category Alimentacao = new() { Id = Guid.NewGuid(), Name = "Alimentação", IsActive = true, IsDefault = true };
    private static readonly Category Lazer = new() { Id = Guid.NewGuid(), Name = "Lazer", IsActive = true, IsDefault = true };
    private static readonly Category Transporte = new() { Id = Guid.NewGuid(), Name = "Transporte", IsActive = true, IsDefault = true };
    private static readonly Category[] Categorias = [Alimentacao, Lazer, Transporte];

    private static readonly CategorizationItem Show = new(Guid.NewGuid(), "SYMPLA *FESTIVAL", TransactionType.Expense);
    private static readonly CategorizationItem Uber = new(Guid.NewGuid(), "UBER *TRIP", TransactionType.Expense);
    private static readonly CategorizationItem Pix = new(Guid.NewGuid(), "PIX ENVIADO JOAO", TransactionType.Expense);

    private readonly FakeAi _ai = new();
    private AiCategorizer Categorizer => new(_ai, new RuleBasedCategorizer(), NullLogger<AiCategorizer>.Instance);

    [Fact]
    public async Task UsaAIA_EasRegrasCompletamOQueElaNaoResolveu()
    {
        // A IA só responde o show; o Uber vai para as regras; o PIX fica pendente.
        _ai.OnCategorize = _ => [new AiCategorization(Show.TransactionId, "Lazer", 0.9m)];

        var result = await Categorizer.SuggestAsync([Show, Uber, Pix], Categorias);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, s => s.TransactionId == Show.TransactionId && s.CategoryId == Lazer.Id && s.Source == CategorySuggestion.Ai);
        Assert.Contains(result, s => s.TransactionId == Uber.TransactionId && s.CategoryId == Transporte.Id && s.Source == CategorySuggestion.Rules);
        Assert.DoesNotContain(result, s => s.TransactionId == Pix.TransactionId);
    }

    [Fact]
    public async Task MotivoDaIA_VemNaSugestao_EODaRegraTambem()
    {
        _ai.OnCategorize = _ => [new AiCategorization(Show.TransactionId, "Lazer", 0.9m, "Sympla vende ingressos de eventos")];

        var result = await Categorizer.SuggestAsync([Show, Uber], Categorias);

        Assert.Equal("Sympla vende ingressos de eventos", result.Single(s => s.TransactionId == Show.TransactionId).Reason);
        Assert.Equal("Contém “uber”", result.Single(s => s.TransactionId == Uber.TransactionId).Reason);
    }

    [Fact]
    public async Task ConfiancaBaixaDaIA_EDescartadaEasRegrasTentam()
    {
        _ai.OnCategorize = _ => [new AiCategorization(Uber.TransactionId, "Lazer", 0.4m)];

        var result = await Categorizer.SuggestAsync([Uber], Categorias);

        var s = Assert.Single(result);
        Assert.Equal(Transporte.Id, s.CategoryId); // regra, não o palpite fraco da IA
        Assert.Equal(CategorySuggestion.Rules, s.Source);
    }

    [Fact]
    public async Task CategoriaInventadaPelaIA_EIgnorada()
    {
        // Descrição que nenhuma regra conhece: se a IA inventa uma categoria, a transação fica pendente.
        var loja = new CategorizationItem(Guid.NewGuid(), "LOJA XPTO 123", TransactionType.Expense);
        _ai.OnCategorize = _ => [new AiCategorization(loja.TransactionId, "Festas", 0.95m)];

        var result = await Categorizer.SuggestAsync([loja], Categorias);

        Assert.Empty(result);
    }

    [Fact]
    public async Task Receita_SoAceitaOrigemDeReceita()
    {
        // A IA chutou uma categoria de gasto para uma receita: é descartada e as regras dão "Outros".
        var outros = new Category { Id = Guid.NewGuid(), Name = "Outros", IsActive = true, IsDefault = true };
        var bolsa = new CategorizationItem(Guid.NewGuid(), "BOLSA ESTAGIO CIEE", TransactionType.Income);
        _ai.OnCategorize = _ => [new AiCategorization(bolsa.TransactionId, "Lazer", 0.9m)];

        var result = await Categorizer.SuggestAsync([bolsa], [.. Categorias, outros]);

        var s = Assert.Single(result);
        Assert.Equal(outros.Id, s.CategoryId);
        Assert.Equal(CategorySuggestion.Rules, s.Source);
    }

    [Fact]
    public async Task Receita_ComOrigemDaIA_EAceita()
    {
        var salario = new Category { Id = Guid.NewGuid(), Name = "Salário", IsActive = true, IsDefault = true };
        var bolsa = new CategorizationItem(Guid.NewGuid(), "BOLSA ESTAGIO CIEE", TransactionType.Income);
        _ai.OnCategorize = _ => [new AiCategorization(bolsa.TransactionId, "Salário", 0.8m)];

        var result = await Categorizer.SuggestAsync([bolsa], [.. Categorias, salario]);

        var s = Assert.Single(result);
        Assert.Equal(salario.Id, s.CategoryId);
        Assert.Equal(CategorySuggestion.Ai, s.Source);
    }

    [Fact]
    public async Task Despesa_NuncaViraSalario()
    {
        var salario = new Category { Id = Guid.NewGuid(), Name = "Salário", IsActive = true, IsDefault = true };
        _ai.OnCategorize = _ => [new AiCategorization(Pix.TransactionId, "Salário", 0.9m)];

        var result = await Categorizer.SuggestAsync([Pix], [.. Categorias, salario]);

        Assert.Empty(result); // PIX enviado sem pista continua pendente
    }

    [Fact]
    public async Task IAFalhando_UsaSoAsRegras()
    {
        _ai.OnCategorize = null; // lança AIUnavailableException

        var result = await Categorizer.SuggestAsync([Uber, Pix], Categorias);

        var s = Assert.Single(result);
        Assert.Equal(Transporte.Id, s.CategoryId);
    }

    [Fact]
    public async Task SemChave_NemChamaAIA()
    {
        _ai.IsConfigured = false;

        await Categorizer.SuggestAsync([Uber], Categorias);

        Assert.Equal(0, _ai.Calls);
    }
}

public class SuggestionServiceTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 11); // quarta (semana de 09/11 a 15/11)
    private readonly TestApp _app = new(Hoje);
    private Guid Maria => _app.UserId;

    private async Task Gasto(string descricao, decimal valor, DateOnly? data = null) =>
        await _app.TransactionService.CreateAsync(Maria, new TransactionRequest
        {
            Description = descricao, Amount = valor, Date = data ?? Hoje, Type = TransactionType.Expense,
            CategoryId = TestApp.Alimentacao.Id,
        });

    private static WeeklyAdvice Analise(decimal confianca = 0.87m) => new(
        new AdviceItem("Você pode economizar R$ 45 essa semana", "Seus gastos com delivery subiram."),
        "Você gastou 40% do orçamento.",
        [new("Cozinhe em casa", "Economiza R$ 45."), new("Ande de ônibus", "Economiza R$ 25."), new("Reserve para a meta", "R$ 50.")],
        confianca);

    [Fact]
    public async Task Generate_ComIA_GravaUmLoteDeCincoSugestoes()
    {
        _app.Ai.OnAdvice = _ => Analise();
        await Gasto("IFOOD", 40m);

        var batch = await _app.SuggestionService.GenerateAsync(Maria);

        Assert.Equal(5, _app.Suggestions.Items.Count);
        Assert.Equal(SuggestionType.WeeklySummary, batch.Headline.Type);
        Assert.Equal("Você pode economizar R$ 45 essa semana", batch.Headline.Title);
        Assert.Equal("Seus gastos com delivery subiram.", batch.Headline.Text);
        Assert.Equal(3, batch.Tips.Count);
        Assert.Equal(0.87m, batch.Confidence);
        Assert.All(_app.Suggestions.Items, s => Assert.NotNull(s.ExpiresAt));
    }

    [Fact]
    public async Task Generate_IAFalhando_UsaAsRegras()
    {
        _app.Ai.OnAdvice = null;
        await Gasto("IFOOD", 100m);

        var batch = await _app.SuggestionService.GenerateAsync(Maria);

        Assert.Equal(1, _app.Ai.Calls);
        Assert.Equal(3, batch.Tips.Count);
        Assert.Contains("Alimentação", batch.Insight.Text);
        Assert.True(batch.Confidence < 0.6m); // regras têm confiança menor
    }

    [Fact]
    public async Task Generate_OrcamentoEstourado_DestaqueViraAlerta()
    {
        _app.Ai.IsConfigured = false;
        await Gasto("Show", 520m);

        var batch = await _app.SuggestionService.GenerateAsync(Maria);

        Assert.Equal(SuggestionType.Alert, batch.Headline.Type);
        Assert.Contains("ultrapassado", batch.Headline.Title);
    }

    [Fact]
    public async Task Generate_ConfiancaForaDoIntervalo_EAjustadaParaZeroAUm()
    {
        _app.Ai.OnAdvice = _ => Analise(confianca: 1.7m);

        var batch = await _app.SuggestionService.GenerateAsync(Maria);

        Assert.Equal(1m, batch.Confidence); // CHECK ck_ai_suggestions_confidence
    }

    [Fact]
    public async Task Snapshot_AporteEmMetaNaoContaComoGastoPorCategoria()
    {
        _app.Ai.OnAdvice = _ => Analise();
        await Gasto("IFOOD", 40m);
        var meta = await _app.GoalService.CreateAsync(Maria, new GoalRequest { Title = "Viagem", TargetAmount = 1000m });
        await _app.GoalService.DepositAsync(Maria, meta.Id, new DepositRequest { Amount = 60m });

        await _app.SuggestionService.GenerateAsync(Maria);

        var snapshot = _app.Ai.LastSnapshot!;
        Assert.Equal(100m, snapshot.TotalSpent);               // o orçamento conta os dois
        Assert.Equal(60m, snapshot.SavedInGoalsThisWeek);
        var categoria = Assert.Single(snapshot.SpendingByCategory);
        Assert.Equal(40m, categoria.Amount);                   // só o IFOOD é "gasto"
        Assert.Equal("Maria", snapshot.FirstName);
        Assert.Equal(5, snapshot.DaysLeft);                    // quarta a domingo
        Assert.Single(snapshot.ActiveGoals);
    }

    [Fact]
    public async Task GetCurrent_DevolveOLoteMaisRecente()
    {
        _app.Ai.IsConfigured = false;
        Assert.Null(await _app.SuggestionService.GetCurrentAsync(Maria));

        await _app.SuggestionService.GenerateAsync(Maria);
        _app.Ai.IsConfigured = true;
        _app.Ai.OnAdvice = _ => Analise();
        await _app.SuggestionService.GenerateAsync(Maria);

        var atual = await _app.SuggestionService.GetCurrentAsync(Maria);
        Assert.Equal("Você pode economizar R$ 45 essa semana", atual!.Headline.Title);
    }

    [Fact]
    public async Task Feedback_ValeParaOLoteInteiro()
    {
        _app.Ai.OnAdvice = _ => Analise();
        var batch = await _app.SuggestionService.GenerateAsync(Maria);

        await _app.SuggestionService.FeedbackAsync(Maria, batch.Headline.Id, useful: true);

        Assert.All(_app.Suggestions.Items, s => Assert.True(s.IsUseful));
        Assert.All(_app.Suggestions.Items, s => Assert.True(s.IsRead));
        Assert.True((await _app.SuggestionService.GetCurrentAsync(Maria))!.Useful);
    }
}
