using System.Globalization;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Microsoft.Extensions.Logging;
using SextouIA.Application.AI;
using SextouIA.Application.Categorization;
using SextouIA.Domain.Enums;

namespace SextouIA.Infrastructure.AI;

/// <summary>
/// IAIService com o Claude (SDK oficial da Anthropic). As respostas usam saída estruturada
/// (OutputConfig.Format com JSON schema), então o JSON sempre segue o formato pedido.
/// Qualquer falha vira AIUnavailableException, e quem chamou usa as regras.
/// </summary>
public sealed class LLMService : IAIService
{
    public const string Undefined = "Indefinido";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private readonly AnthropicClient? _client;
    private readonly AIOptions _options;
    private readonly ILogger<LLMService> _logger;

    public LLMService(AIOptions options, ILogger<LLMService> logger)
    {
        _options = options;
        _logger = logger;
        if (!string.IsNullOrWhiteSpace(options.ApiKey))
        {
            _client = new AnthropicClient
            {
                ApiKey = options.ApiKey,
                Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds),
                MaxRetries = 2, // o SDK repete sozinho 408/409/429/5xx e falhas de conexão
            };
        }
    }

    public bool IsConfigured => _client is not null;

    // ---------------- Categorização ----------------

    private const string CategorizeSystem = """
        Você classifica transações de extratos bancários brasileiros nas categorias de um app de finanças pessoais.

        Para cada transação, escolha exatamente uma categoria da lista recebida, usando a descrição (nome do estabelecimento, tipo de operação, abreviações comuns de extrato) e se é despesa ou receita.
        Receita (dinheiro que entrou) não é gasto: use só Salário (pagamento do trabalho: salário, bolsa de estágio, pró-labore), Freelance (um serviço que a pessoa fez), Investimentos (rendimentos, juros, resgates, dividendos) ou Outros (PIX recebido de uma pessoa, venda, presente, reembolso, estorno). Na dúvida, uma receita é Outros, nunca "Indefinido".
        Despesa nunca é Salário nem Freelance.
        Para despesas, use "Indefinido" quando a descrição não permitir saber, por exemplo um PIX ou TED para uma pessoa sem outra pista. É melhor deixar pendente do que chutar: a pessoa revisa depois.
        Em confidence, informe de 0 a 1 o quanto você tem certeza.
        Em reason, diga em até 12 palavras o que na descrição levou à categoria, para a pessoa conferir. Exemplos: "Recebedor é uma loja de roupas", "iFood é delivery de comida", "Bolsa de estágio é pagamento do trabalho". Não repita CPF, CNPJ nem números de conta.
        Devolva um resultado para cada índice recebido.
        """;

    public async Task<IReadOnlyList<AiCategorization>> CategorizeAsync(
        IReadOnlyList<CategorizationItem> items, IReadOnlyList<string> categoryNames, CancellationToken cancellationToken = default)
    {
        var result = new List<AiCategorization>();
        if (items.Count == 0 || categoryNames.Count == 0) return result;

        var allowed = categoryNames.Append(Undefined).Distinct().ToArray();
        var schema = Schema(new
        {
            type = "object",
            properties = new
            {
                results = new
                {
                    type = "array",
                    items = new
                    {
                        type = "object",
                        properties = new
                        {
                            index = new { type = "integer" },
                            category = new { type = "string", @enum = allowed },
                            confidence = new { type = "number" },
                            reason = new { type = "string" },
                        },
                        required = new[] { "index", "category", "confidence", "reason" },
                        additionalProperties = false,
                    },
                },
            },
            required = new[] { "results" },
            additionalProperties = false,
        });

        foreach (var chunk in items.Chunk(Math.Max(_options.CategorizationBatchSize, 1)))
        {
            // Índices curtos em vez dos ids do banco: menos tokens e nenhum id inventado.
            var payload = JsonSerializer.Serialize(new
            {
                categorias = categoryNames,
                transacoes = chunk.Select((t, i) => new
                {
                    indice = i,
                    descricao = t.Description,
                    tipo = t.Type == TransactionType.Income ? "receita" : "despesa",
                }),
            }, Json);

            var answer = await AskAsync<CategorizeAnswer>(CategorizeSystem, payload, schema, Effort.Low, cancellationToken);
            foreach (var r in answer.Results)
            {
                if (r.Index < 0 || r.Index >= chunk.Length || r.Category == Undefined) continue;
                var item = chunk[r.Index];
                // Receita só com origem de receita, despesa sem Salário/Freelance; o resto vai para as regras.
                if (!IncomeOrigins.Fits(r.Category, item.Type)) continue;
                result.Add(new AiCategorization(item.TransactionId, r.Category, Math.Clamp(r.Confidence, 0m, 1m), ShortReason(r.Reason)));
            }
        }

        return result;
    }

    private sealed record CategorizeAnswer(List<CategorizeResultItem> Results);
    private sealed record CategorizeResultItem(int Index, string Category, decimal Confidence, string? Reason);

    /// <summary>Motivo limpo e dentro do limite da coluna category_reason.</summary>
    private static string? ShortReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return null;
        var text = reason.Trim();
        return text.Length <= CategorySuggestion.MaxReasonLength ? text : text[..(CategorySuggestion.MaxReasonLength - 1)] + "…";
    }

    // ---------------- Sugestões semanais ----------------

    private const string AdviceSystem = """
        Você é o assistente financeiro do SextouIA, um app de planejamento financeiro semanal para jovens de 18 a 30 anos no Brasil. A semana do app vai de segunda a domingo, e o orçamento da semana é a renda semanal da pessoa.

        Você recebe o resumo da semana atual em JSON e escreve uma análise curta para a pessoa:
        - headline: o destaque que aparece no início do app. title com até 60 caracteres (por exemplo, "Você pode economizar R$ 45 essa semana") e text com 1 ou 2 frases explicando o porquê.
        - insight: 2 ou 3 frases sobre a semana: quanto do orçamento já foi usado, qual categoria pesa mais e como ela se compara com a média das semanas anteriores (quando houver média).
        - tips: exatamente 3 dicas práticas para o restante da semana. title é uma ação curta (por exemplo, "Cozinhe mais em casa"); text explica a dica usando números do resumo e quanto dá para economizar.
        - confidence: de 0 a 1, o quanto os dados sustentam a análise. Com poucas despesas ou no começo da semana, a confiança é menor.

        Como escrever:
        - Português do Brasil, tom amigável e direto, sem julgamentos e sem jargão financeiro.
        - Use apenas os números e nomes do resumo; não invente gastos, estabelecimentos nem metas. Valores no formato R$ 1.234,56.
        - savedInGoalsThisWeek é dinheiro guardado em metas, não um gasto a cortar.
        - Se houver metas ativas com weeklyAmount, uma das dicas pode ser reservar esse valor para a meta.
        - Se o orçamento já foi ultrapassado (available negativo), o destaque diz isso com clareza e as dicas focam em segurar os gastos até domingo.
        - Não recomende investimentos específicos (ações, criptomoedas ou produtos financeiros).
        """;

    private static readonly Dictionary<string, JsonElement> AdviceSchema = Schema(new
    {
        type = "object",
        properties = new
        {
            headline = AdviceItemSchema(),
            insight = new { type = "string" },
            tips = new { type = "array", items = AdviceItemSchema() },
            confidence = new { type = "number" },
        },
        required = new[] { "headline", "insight", "tips", "confidence" },
        additionalProperties = false,
    });

    private static object AdviceItemSchema() => new
    {
        type = "object",
        properties = new { title = new { type = "string" }, text = new { type = "string" } },
        required = new[] { "title", "text" },
        additionalProperties = false,
    };

    public async Task<WeeklyAdvice> GenerateWeeklyAdviceAsync(WeeklySnapshot snapshot, CancellationToken cancellationToken = default)
    {
        var payload = JsonSerializer.Serialize(snapshot, Json);
        var answer = await AskAsync<WeeklyAdvice>(AdviceSystem, payload, AdviceSchema, Effort.Medium, cancellationToken);

        if (answer.Tips.Count < 3 || string.IsNullOrWhiteSpace(answer.Headline.Title) || string.IsNullOrWhiteSpace(answer.Insight))
            throw new AIUnavailableException("A IA devolveu uma análise incompleta.");

        return answer with { Tips = answer.Tips.Take(3).ToList() };
    }

    // ---------------- Chamada ao Claude ----------------

    private async Task<T> AskAsync<T>(
        string system, string userJson, Dictionary<string, JsonElement> schema, Effort effort, CancellationToken cancellationToken)
    {
        if (_client is null) throw new AIUnavailableException("IA não configurada (AI:ApiKey).");

        Message response;
        try
        {
            response = await _client.Messages.Create(new MessageCreateParams
            {
                Model = _options.Model,
                MaxTokens = 16000,
                System = system,
                Messages = [new UserMessageParam { Content = userJson }],
                OutputConfig = new OutputConfig
                {
                    Effort = effort,
                    Format = new JsonOutputFormat { Schema = schema },
                },
            }, cancellationToken);
        }
        catch (AnthropicUnauthorizedException ex)
        {
            _logger.LogError(ex, "Chave da IA recusada (AI:ApiKey inválida?). Usando as regras.");
            throw new AIUnavailableException("Chave da IA inválida.", ex);
        }
        catch (AnthropicRateLimitException ex)
        {
            _logger.LogWarning(ex, "Limite de uso da IA atingido. Usando as regras.");
            throw new AIUnavailableException("Limite de uso da IA atingido.", ex);
        }
        catch (Anthropic5xxException ex)
        {
            _logger.LogWarning(ex, "IA indisponível no momento (erro do servidor). Usando as regras.");
            throw new AIUnavailableException("IA indisponível no momento.", ex);
        }
        catch (AnthropicIOException ex)
        {
            _logger.LogWarning(ex, "Sem conexão com a IA. Usando as regras.");
            throw new AIUnavailableException("Sem conexão com a IA.", ex);
        }
        catch (AnthropicApiException ex)
        {
            _logger.LogError(ex, "Erro na chamada à IA. Usando as regras.");
            throw new AIUnavailableException("Erro na chamada à IA.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "A IA demorou mais de {Seconds}s. Usando as regras.", _options.TimeoutSeconds);
            throw new AIUnavailableException("A IA demorou demais para responder.", ex);
        }

        // Recusa e corte por max_tokens: o conteúdo não é uma resposta completa.
        if (response.StopReason == "refusal" || response.StopReason == "max_tokens")
        {
            _logger.LogWarning("IA não concluiu a resposta (stop_reason {StopReason}). Usando as regras.", response.StopReason);
            throw new AIUnavailableException($"A IA não concluiu a resposta ({response.StopReason}).");
        }

        var text = string.Concat(response.Content.Select(b => b.Value).OfType<TextBlock>().Select(t => t.Text));
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json)
                ?? throw new AIUnavailableException("A IA devolveu uma resposta vazia.");
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Resposta da IA fora do formato esperado. Usando as regras.");
            throw new AIUnavailableException("Resposta da IA fora do formato esperado.", ex);
        }
    }

    private static Dictionary<string, JsonElement> Schema(object definition) =>
        JsonSerializer.SerializeToElement(definition)
            .EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.Clone());
}
