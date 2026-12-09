using System.Text.RegularExpressions;
using SextouIA.Application.Categorization;
using SextouIA.Domain.Entities;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.Imports;

namespace SextouIA.Infrastructure.Categorization;

/// <summary>
/// Categoriza por palavras-chave de estabelecimentos comuns no Brasil. É o categorizador da Sprint 5
/// e a reserva da IA na Sprint 6 (sem AI:ApiKey ou se a API do LLM falhar).
/// A ordem importa: vale a primeira regra que bater ("uber eats" vem antes de "uber").
/// </summary>
public class RuleBasedCategorizer : ICategorizer
{
    // Palavras sem acento e em minúsculas (a descrição é normalizada do mesmo jeito).
    private static readonly (string Category, string[] Keywords)[] ExpenseRules =
    [
        ("Alimentação", ["uber eats", "ifood", "i food", "rappi", "ze delivery", "aiqfome", "james delivery"]),
        ("Assinaturas", ["netflix", "spotify", "amazon prime", "prime video", "primevideo", "disney", "hbo", "max.com",
            "globoplay", "paramount", "youtube premium", "youtube", "deezer", "apple.com", "apple com bill", "itunes",
            "icloud", "google one", "google storage", "chatgpt", "openai", "crunchyroll", "game pass", "playstation plus",
            "ps plus", "canva", "microsoft 365", "office 365", "dropbox", "adobe"]),
        ("Transporte", ["uber", "99app", "99 app", "99pop", "99 pop", "99taxi", "99 taxi", "cabify", "indriver", "taxi",
            "posto", "combustivel", "gasolina", "etanol", "shell", "ipiranga", "petrobras", "br mania", "estacionamento",
            "estapar", "zona azul", "pedagio", "sem parar", "conectcar", "veloe", "metro", "trensurb", "onibus", "passagem",
            "rodoviaria", "buser", "clickbus", "bilhete unico", "mecanica", "auto pecas", "detran", "ipva"]),
        ("Alimentação", ["restaurante", "lanchonete", "lancheria", "padaria", "panificadora", "confeitaria", "pizzaria",
            "pizza", "hamburgueria", "burger", "mcdonald", "mc donald", "bobs", "subway", "habibs", "outback", "starbucks",
            "cafeteria", "cafe", "acougue", "hortifruti", "supermercado", "mercado", "atacadao", "assai", "carrefour",
            "zaffari", "bourbon", "nacional", "big", "pao de acucar", "sacolao", "mercearia", "emporio", "bar", "chopp",
            "sorveteria", "doceria", "marmita", "food"]),
        ("Moradia", ["aluguel", "condominio", "imobiliaria", "energia", "ceee", "rge", "cemig", "enel", "copel", "celesc",
            "equatorial", "agua", "corsan", "sabesp", "saneamento", "dmae", "ultragaz", "liquigas", "internet", "vivo",
            "claro", "tim", "oi", "iptu", "sky"]),
        ("Saúde", ["farmacia", "drogaria", "droga raia", "drogasil", "panvel", "pague menos", "sao joao", "drogao", "unimed",
            "hapvida", "amil", "hospital", "clinica", "laboratorio", "exame", "consulta", "medico", "dentista", "odonto",
            "psicolog", "fisioterap", "academia", "smart fit", "smartfit", "bluefit", "gympass", "wellhub", "totalpass",
            "otica"]),
        ("Educação", ["escola", "colegio", "faculdade", "universidade", "ulbra", "unisinos", "pucrs", "ufrgs", "mensalidade",
            "matricula", "curso", "udemy", "alura", "coursera", "duolingo", "livraria", "livro", "saraiva", "papelaria"]),
        ("Lazer", ["cinema", "cinemark", "cinepolis", "ingresso", "sympla", "eventim", "ticketmaster", "teatro", "show",
            "parque", "steam", "playstation", "psn", "xbox", "nintendo", "epic games", "riot", "hotel", "pousada", "airbnb",
            "booking", "decolar", "latam", "gol linhas", "azul linhas", "viagem", "boliche"]),
        ("Vestuário", ["renner", "riachuelo", "c&a", "cea", "zara", "hering", "marisa", "pernambucanas", "shein", "centauro",
            "netshoes", "nike", "adidas", "arezzo", "havaianas", "calcados", "sapataria", "roupa", "moda"]),
        ("Pets", ["petz", "cobasi", "petshop", "pet shop", "pet center", "veterinari", "racao", "agropet"]),
        ("Investimentos", ["aplicacao", "investimento", "cdb", "tesouro direto", "poupanca", "corretora", "nuinvest",
            "xp invest", "rico invest", "btg"]),
    ];

    private static readonly (string Category, string[] Keywords)[] IncomeRules =
    [
        ("Salário", ["salario", "folha de pagamento", "pagamento de salario", "proventos", "remuneracao", "vencimentos"]),
        ("Freelance", ["freela", "freelance", "servicos prestados", "honorarios"]),
        ("Investimentos", ["rendimento", "resgate", "dividendo", "juros sobre capital", "jcp"]),
    ];

    private static readonly (string Category, Regex Pattern)[] CompiledExpense = Compile(ExpenseRules);
    private static readonly (string Category, Regex Pattern)[] CompiledIncome = Compile(IncomeRules);

    public Task<IReadOnlyList<CategorySuggestion>> SuggestAsync(
        IReadOnlyList<CategorizationItem> items, IReadOnlyList<Category> categories, CancellationToken cancellationToken = default)
    {
        // Só categorias padrão do sistema, pelo nome (as personalizadas entram com a IA na Sprint 6).
        var byName = categories.Where(c => c.UserId is null).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First().Id);
        var suggestions = new List<CategorySuggestion>();

        foreach (var item in items)
        {
            var match = Explain(item.Description, item.Type);
            if (match is not null && byName.TryGetValue(match.Value.Category, out var categoryId))
                suggestions.Add(new CategorySuggestion(item.TransactionId, categoryId, CategorySuggestion.Rules, match.Value.Reason));
        }

        return Task.FromResult<IReadOnlyList<CategorySuggestion>>(suggestions);
    }

    /// <summary>
    /// Nome da categoria sugerida. Despesa sem regra fica pendente (null); receita sem regra vira
    /// "Outros" ("Outra entrada" no app), porque toda entrada tem uma das 4 origens.
    /// </summary>
    public static string? Match(string description, TransactionType type) => Explain(description, type)?.Category;

    /// <summary>Categoria e motivo para a pessoa conferir: a palavra-chave que casou, ou a entrada sem pista.</summary>
    public static (string Category, string Reason)? Explain(string description, TransactionType type)
    {
        var text = " " + StatementText.Normalize(description).Replace('*', ' ') + " ";
        var rules = type == TransactionType.Income ? CompiledIncome : CompiledExpense;
        foreach (var (category, pattern) in rules)
        {
            var found = pattern.Match(text);
            if (found.Success) return (category, $"Contém “{found.Value.Trim()}”");
        }
        return type == TransactionType.Income ? (IncomeOrigins.Fallback, "Entrada sem pista de origem") : null;
    }

    private static (string, Regex)[] Compile((string Category, string[] Keywords)[] rules) =>
        rules.Select(r =>
        {
            // Palavras curtas (até 4 letras) precisam ser a palavra inteira ("bar" não casa com "barbearia");
            // as longas podem ser começo de palavra ("farmacia" casa com "farmacias").
            var alternatives = r.Keywords.Select(k =>
                k.Length <= 4 ? $@"(?<![a-z0-9]){Regex.Escape(k)}(?![a-z0-9])" : $@"(?<![a-z0-9]){Regex.Escape(k)}");
            return (r.Category, new Regex(string.Join('|', alternatives), RegexOptions.Compiled | RegexOptions.CultureInvariant));
        }).ToArray();
}
