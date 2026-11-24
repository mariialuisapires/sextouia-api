// Ferramenta da defesa do TCC (não faz parte da API).
//   dotnet run --project backend/tools/SextouIA.CategorizacaoBench -- gerar-ofx
//   dotnet run --project backend/tools/SextouIA.CategorizacaoBench -- comparar [--rodadas 3]
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using SextouIA.Application.AI;
using SextouIA.Application.Categorization;
using SextouIA.Domain;
using SextouIA.Domain.Enums;
using SextouIA.Infrastructure.AI;
using SextouIA.Infrastructure.Categorization;
using SextouIA.Infrastructure.Imports;

const string ApiUserSecretsId = "2add3560-448a-4bb1-a57f-a0f952b4be17"; // o mesmo do SextouIA.API.csproj

var root = FindRepoRoot();
var gabaritoPath = Path.Combine(root, "docs", "exemplos", "demo", "gabarito.csv");
var ofxPath = Path.Combine(root, "docs", "exemplos", "demo", "extrato_demo.ofx");
var reportPath = Path.Combine(root, "docs", "demo", "comparacao_ia_regras.md");

var saoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, saoPaulo));

switch (args.FirstOrDefault())
{
    case "gerar-ofx":
        GenerateOfx();
        return 0;
    case "comparar":
        var rounds = args.SkipWhile(a => a != "--rodadas").Skip(1).Select(int.Parse).FirstOrDefault(1);
        return await CompareAsync(Math.Clamp(rounds, 1, 5));
    default:
        Console.WriteLine("Uso: gerar-ofx | comparar [--rodadas N]");
        return 1;
}

// ---------------- gerar-ofx ----------------

void GenerateOfx()
{
    var lines = ReadGabarito();
    var monday = Week.StartOf(today);
    var entries = lines.Select((l, i) =>
    {
        var date = monday.AddDays(7 * l.Week + l.Day - 1);
        if (date > today) date = today; // o app ignora datas futuras
        return (Line: l, Date: date, Id: $"DEMO{i + 1:000}");
    }).OrderBy(e => e.Date).ToList();

    var sb = new StringBuilder();
    sb.AppendLine("OFXHEADER:100");
    sb.AppendLine("DATA:OFXSGML");
    sb.AppendLine("VERSION:102");
    sb.AppendLine("SECURITY:NONE");
    sb.AppendLine("ENCODING:UTF-8");
    sb.AppendLine("CHARSET:NONE");
    sb.AppendLine("COMPRESSION:NONE");
    sb.AppendLine("OLDFILEUID:NONE");
    sb.AppendLine("NEWFILEUID:NONE");
    sb.AppendLine();
    sb.AppendLine("<OFX>");
    sb.AppendLine("<BANKMSGSRSV1><STMTTRNRS><TRNUID>1<STATUS><CODE>0<SEVERITY>INFO</STATUS>");
    sb.AppendLine("<STMTRS><CURDEF>BRL<BANKACCTFROM><BANKID>0000<ACCTID>00000-0<ACCTTYPE>CHECKING</BANKACCTFROM>");
    sb.AppendLine($"<BANKTRANLIST><DTSTART>{Ofx(entries[0].Date)}<DTEND>{Ofx(today)}");
    foreach (var (line, date, id) in entries)
    {
        var type = line.Amount < 0 ? "DEBIT" : "CREDIT";
        var amount = line.Amount.ToString("0.00", CultureInfo.InvariantCulture);
        sb.AppendLine($"<STMTTRN><TRNTYPE>{type}<DTPOSTED>{Ofx(date)}<TRNAMT>{amount}<FITID>{id}<MEMO>{line.Description}</STMTTRN>");
    }
    sb.AppendLine("</BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1>");
    sb.AppendLine("</OFX>");

    File.WriteAllText(ofxPath, sb.ToString(), new UTF8Encoding(false));
    Console.WriteLine($"OK: {entries.Count} lançamentos de {entries[0].Date:dd/MM} a {today:dd/MM} em {Path.GetRelativePath(root, ofxPath)}");

    static string Ofx(DateOnly d) => $"{d:yyyyMMdd}120000[-3:BRT]";
}

// ---------------- comparar ----------------

async Task<int> CompareAsync(int rounds)
{
    if (!File.Exists(ofxPath))
    {
        Console.WriteLine("Rode antes: gerar-ofx");
        return 1;
    }

    // Lê o OFX com o mesmo leitor do app e casa cada lançamento com a linha do gabarito pela descrição.
    var expected = ReadGabarito().ToDictionary(l => l.Description, l => l.Expected);
    var parsed = new OfxParser().Parse(File.ReadAllBytes(ofxPath)).Transactions;
    var rows = parsed.Select(p => new Row(
        new CategorizationItem(Guid.NewGuid(), p.Description, p.Amount < 0 ? TransactionType.Expense : TransactionType.Income),
        expected[p.Description])).ToList();
    var items = rows.Select(r => r.Item).ToList();

    var categoryNames = CategoryNames();
    foreach (var r in rows)
        r.Rules = RuleBasedCategorizer.Match(r.Item.Description, r.Item.Type);

    var config = new ConfigurationBuilder().AddUserSecrets(ApiUserSecretsId).AddEnvironmentVariables().Build();
    var options = new AIOptions { ApiKey = config["AI:ApiKey"] };
    if (config["AI:Model"] is { Length: > 0 } model) options.Model = model;
    var ai = new LLMService(options, NullLogger<LLMService>.Instance);

    var aiRuns = new List<Dictionary<Guid, AiCategorization>>();
    string? aiError = null;
    if (ai.IsConfigured)
    {
        for (var i = 1; i <= rounds; i++)
        {
            Console.WriteLine($"Chamando a IA ({options.Model}), rodada {i} de {rounds}...");
            try
            {
                var answers = await ai.CategorizeAsync(items, categoryNames);
                aiRuns.Add(answers.ToDictionary(a => a.TransactionId));
            }
            catch (AIUnavailableException ex)
            {
                aiError = ex.Message;
                break;
            }
        }
    }

    // Rodada 1 na tabela; as outras só entram no resumo (o LLM não é determinístico).
    if (aiRuns.Count > 0)
    {
        foreach (var r in rows)
        {
            if (aiRuns[0].TryGetValue(r.Item.TransactionId, out var a))
            {
                r.Ai = a.CategoryName;
                r.AiConfidence = a.Confidence;
            }
        }
    }
    foreach (var r in rows) r.Final = FinalOf(r.Item.TransactionId, r.Rules, aiRuns.FirstOrDefault(), categoryNames);

    var report = BuildReport(rows, aiRuns, categoryNames, options.Model, ai.IsConfigured, aiError);
    Directory.CreateDirectory(Path.GetDirectoryName(reportPath)!);
    File.WriteAllText(reportPath, report, new UTF8Encoding(false));

    var n = rows.Count;
    Console.WriteLine($"Regras: {rows.Count(r => r.Rules == r.Expected)}/{n} certas");
    if (aiRuns.Count > 0) Console.WriteLine($"App (IA + regras), rodada 1: {rows.Count(r => r.Final == r.Expected)}/{n} certas");
    else Console.WriteLine(aiError is null ? "IA não configurada (sem AI:ApiKey): só regras." : $"IA indisponível: {aiError}");
    Console.WriteLine($"Relatório: {Path.GetRelativePath(root, reportPath)}");
    return 0;
}

// Mesma regra do AiCategorizer: vale a IA com confiança >= 0,6 e categoria da lista; senão, as regras.
static string? FinalOf(Guid id, string? rules, Dictionary<Guid, AiCategorization>? run, IReadOnlyList<string> names)
{
    if (run is not null && run.TryGetValue(id, out var a) && a.Confidence >= AiCategorizer.MinConfidence && names.Contains(a.CategoryName))
        return a.CategoryName;
    return rules;
}

string BuildReport(List<Row> rows, List<Dictionary<Guid, AiCategorization>> aiRuns, IReadOnlyList<string> names,
    string model, bool configured, string? aiError)
{
    var n = rows.Count;
    var md = new StringBuilder();
    md.AppendLine("# Comparação: categorização por regras × IA");
    md.AppendLine();
    md.AppendLine($"Gerado em {DateTime.Now:dd/MM/yyyy HH:mm} por `backend/tools/SextouIA.CategorizacaoBench` (`comparar`). " +
                  $"Extrato fictício `docs/exemplos/demo/extrato_demo.ofx` ({n} lançamentos), gabarito em `docs/exemplos/demo/gabarito.csv`.");
    md.AppendLine();
    if (aiRuns.Count > 0)
        md.AppendLine($"IA: modelo `{model}`, {aiRuns.Count} rodada(s). A tabela mostra a rodada 1. \"App\" é o que o SextouIA faz: " +
                      $"usa a IA quando a confiança é ≥ {AiCategorizer.MinConfidence.ToString(CultureInfo.GetCultureInfo("pt-BR"))} e, senão, as regras.");
    else
        md.AppendLine(configured
            ? $"**A IA falhou** ({aiError}); só as regras foram medidas."
            : "**IA não configurada** (sem `AI:ApiKey` no user-secrets): só as regras foram medidas.");
    md.AppendLine();

    // Resumo
    md.AppendLine("## Resumo");
    md.AppendLine();
    md.AppendLine("| Abordagem | Certas | Erradas | Sem resposta (fica pendente) |");
    md.AppendLine("| --- | ---: | ---: | ---: |");
    md.AppendLine(SummaryRow("Só regras", rows.Select(r => (r.Rules, r.Expected))));
    for (var i = 0; i < aiRuns.Count; i++)
    {
        var run = aiRuns[i];
        var suffix = aiRuns.Count > 1 ? $", rodada {i + 1}" : "";
        md.AppendLine(SummaryRow($"Só IA{suffix}", rows.Select(r =>
            (run.TryGetValue(r.Item.TransactionId, out var a) && a.Confidence >= AiCategorizer.MinConfidence && names.Contains(a.CategoryName)
                ? a.CategoryName : null, r.Expected))));
        md.AppendLine(SummaryRow($"App: IA + regras{suffix}", rows.Select(r => (FinalOf(r.Item.TransactionId, r.Rules, run, names), r.Expected))));
    }
    md.AppendLine();
    md.AppendLine("\"Sem resposta\" = a abordagem não sugeriu nada (ou a IA ficou abaixo da confiança mínima); no app, o lançamento fica para a pessoa escolher.");
    md.AppendLine();

    if (aiRuns.Count > 0)
    {
        var helped = rows.Where(r => r.Rules != r.Expected && r.Final == r.Expected).ToList();
        var hurt = rows.Where(r => r.Rules == r.Expected && r.Final != r.Expected).ToList();
        md.AppendLine($"## Onde a IA ajudou ({helped.Count})");
        md.AppendLine();
        md.AppendLine("As regras erraram ou não acharam; com a IA, o app acertou.");
        md.AppendLine();
        foreach (var r in helped) md.AppendLine($"- `{r.Item.Description}`: regras → {Show(r.Rules)}; app → **{r.Final}**");
        if (helped.Count == 0) md.AppendLine("- Nenhum caso.");
        md.AppendLine();
        md.AppendLine($"## Onde a IA atrapalhou ({hurt.Count})");
        md.AppendLine();
        md.AppendLine("As regras acertavam, mas a IA respondeu outra categoria com confiança suficiente.");
        md.AppendLine();
        foreach (var r in hurt) md.AppendLine($"- `{r.Item.Description}`: esperado {r.Expected}; app → **{Show(r.Final)}** (IA {Confidence(r.AiConfidence)})");
        if (hurt.Count == 0) md.AppendLine("- Nenhum caso.");
        md.AppendLine();
    }

    var manual = rows.Where(r => r.Final != r.Expected).ToList();
    md.AppendLine($"## Ainda precisaram de correção manual ({manual.Count} de {n})");
    md.AppendLine();
    foreach (var r in manual) md.AppendLine($"- `{r.Item.Description}`: esperado {r.Expected}; app → {Show(r.Final)}");
    if (manual.Count == 0) md.AppendLine("- Nenhum.");
    md.AppendLine();

    // Tabela completa
    md.AppendLine("## Lançamento a lançamento");
    md.AppendLine();
    md.AppendLine("| # | Descrição | Tipo | Esperada | Regras | IA (confiança) | App | |");
    md.AppendLine("| ---: | --- | --- | --- | --- | --- | --- | :---: |");
    var k = 0;
    foreach (var r in rows)
    {
        k++;
        var aiCell = aiRuns.Count == 0 ? "—" : r.Ai is null ? "sem resposta" : $"{r.Ai} ({Confidence(r.AiConfidence)})";
        md.AppendLine($"| {k} | `{r.Item.Description}` | {(r.Item.Type == TransactionType.Expense ? "despesa" : "receita")} | {r.Expected} | " +
                      $"{Mark(r.Rules, r.Expected)} | {aiCell} | {Mark(r.Final, r.Expected)} | {(r.Final == r.Expected ? "✔" : "✘")} |");
    }
    md.AppendLine();
    md.AppendLine("O gabarito é o julgamento da autora; casos ambíguos (PIX para pessoas, marketplaces, tarifas) foram marcados como \"Outros\", " +
                  "porque as 13 categorias padrão não têm uma mais específica.");
    md.AppendLine();
    md.AppendLine("**Limite da medição:** o extrato foi montado de propósito com casos difíceis para as regras (cerca de 4 em cada 10), " +
                  "para mostrar a diferença na demonstração. Por isso, os percentuais não representam a taxa de acerto num extrato real, " +
                  "em que estabelecimentos conhecidos (iFood, Uber, mercados, farmácias) costumam ser a maioria.");
    return md.ToString();

    static string SummaryRow(string label, IEnumerable<(string? Got, string Expected)> results)
    {
        var list = results.ToList();
        var right = list.Count(x => x.Got == x.Expected);
        var none = list.Count(x => x.Got is null);
        var wrong = list.Count - right - none;
        var pct = (100.0 * right / list.Count).ToString("0", CultureInfo.InvariantCulture);
        return $"| {label} | {right} de {list.Count} ({pct}%) | {wrong} | {none} |";
    }
}

static string Show(string? category) => category ?? "sem resposta";
static string Mark(string? got, string expected) => got is null ? "—" : got == expected ? got : $"~~{got}~~";
static string Confidence(decimal? c) => c?.ToString("0.00", CultureInfo.GetCultureInfo("pt-BR")) ?? "—";

// ---------------- apoio ----------------

List<GabaritoLine> ReadGabarito()
{
    return File.ReadAllLines(gabaritoPath, Encoding.UTF8)
        .Where(l => l.Length > 0 && !l.StartsWith('#') && !l.StartsWith("descricao;"))
        .Select(l => l.Split(';'))
        .Select(f => new GabaritoLine(f[0].Trim(), decimal.Parse(f[1], CultureInfo.InvariantCulture), int.Parse(f[2]), int.Parse(f[3]), f[4].Trim()))
        .ToList();
}

// As 13 categorias padrão (categories.user_id NULL), na ordem do script do banco.
IReadOnlyList<string> CategoryNames()
{
    var sql = File.ReadAllText(Path.Combine(root, "database", "01_sextouia_database.sql"));
    var insert = sql[sql.IndexOf("INSERT INTO categories", StringComparison.Ordinal)..];
    insert = insert[..insert.IndexOf(';')];
    return System.Text.RegularExpressions.Regex.Matches(insert, @"\(\s*'([^']+)'").Select(m => m.Groups[1].Value).ToList();
}

static string FindRepoRoot()
{
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        if (File.Exists(Path.Combine(dir.FullName, "database", "01_sextouia_database.sql"))) return dir.FullName;
    throw new DirectoryNotFoundException("Não achei a raiz do repositório (pasta com database/01_sextouia_database.sql).");
}

record GabaritoLine(string Description, decimal Amount, int Week, int Day, string Expected);

sealed class Row(CategorizationItem item, string expected)
{
    public CategorizationItem Item { get; } = item;
    public string Expected { get; } = expected;
    public string? Rules { get; set; }
    public string? Ai { get; set; }
    public decimal? AiConfidence { get; set; }
    public string? Final { get; set; }
}
