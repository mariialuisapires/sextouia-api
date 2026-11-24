using System.Text;
using CsvHelper;
using SextouIA.Application.Common;
using SextouIA.Application.Imports;
using SextouIA.Domain.Enums;

namespace SextouIA.Infrastructure.Imports;

/// <summary>
/// Lê CSV de extrato reconhecendo as colunas pelo nome, não pela posição, para aceitar vários bancos:
/// Nubank conta (Data,Valor,Identificador,Descrição), Nubank cartão (date,category,title,amount),
/// Inter (Data Lançamento;Histórico;Descrição;Valor;Saldo, com linhas de cabeçalho antes) e
/// bancos com colunas separadas de Débito e Crédito.
/// </summary>
public class CsvStatementParser : IStatementParser
{
    public TransactionSource Format => TransactionSource.Csv;

    public bool CanParse(string fileName, byte[] content) =>
        Path.GetExtension(fileName).Equals(".csv", StringComparison.OrdinalIgnoreCase);

    private static readonly string[] DescriptionKeys =
        ["historico", "descricao", "title", "titulo", "estabelecimento", "memo", "detalhe", "lancamento", "description"];

    public ParsedStatement Parse(byte[] content)
    {
        var lines = StatementText.Decode(content).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

        // Alguns bancos colocam dados da conta antes do cabeçalho: procura a primeira linha que pareça cabeçalho.
        for (var i = 0; i < Math.Min(lines.Length, 30); i++)
        {
            var delimiter = DetectDelimiter(lines[i]);
            var headers = SplitHeader(lines[i], delimiter);
            var map = ColumnMap.TryCreate(headers);
            if (map is null) continue;

            var body = string.Join('\n', lines.Skip(i));
            return ReadRows(body, headerLine: i + 1, delimiter, map);
        }

        throw new BusinessRuleException(
            "Não reconheci as colunas do CSV. Ele precisa ter colunas de data, descrição e valor (ou débito/crédito).");
    }

    /// <param name="headerLine">Linha do arquivo (1 = primeira) onde está o cabeçalho.</param>
    private static ParsedStatement ReadRows(string body, int headerLine, string delimiter, ColumnMap map)
    {
        // CsvHelper 34: padrões já aceitam linhas com nº diferente de colunas, campo faltando (vazio)
        // e aspas mal fechadas (recupera), o que é comum em extratos exportados por bancos.
        var options = new CsvReaderOptions
        {
            Separator = delimiter[0],
            HasHeader = true,
            TrimWhitespace = true,
            TrackLineNumbers = true, // para dizer à pessoa em que linha do arquivo está o problema
        };

        // Com ";" os valores costumam vir no formato brasileiro (1.234,56).
        var commaIsDecimal = delimiter != ",";
        var result = new List<ParsedTransaction>();
        var skipped = new List<SkippedLine>();

        using var csv = CsvReader.Create(new StringReader(body), options);
        while (csv.Read())
        {
            string Field(int index) => index < csv.FieldCount ? csv.GetString(index) : "";

            // Linha em branco (ou só com separadores) não é lançamento: ignora em silêncio.
            var hasContent = false;
            for (var c = 0; c < csv.FieldCount && !hasContent; c++)
                hasContent = !string.IsNullOrWhiteSpace(csv.GetString(c));
            if (!hasContent) continue;

            var line = headerLine - 1 + (int)csv.LineNumber; // o corpo começa na linha do cabeçalho
            void Skip(string reason) =>
                skipped.Add(new SkippedLine(line, reason, SkippedLine.Cut(Encoding.UTF8.GetString(csv.RawRecord))));

            // Linhas de saldo/rodapé costumam vir sem data: também são avisadas, porque podem ser um gasto mal exportado.
            var rawDate = Field(map.Date).Trim();
            if (!StatementText.TryParseDate(rawDate, out var date))
            {
                Skip(rawDate.Length == 0 ? "sem data" : $"data inválida ('{rawDate}')");
                continue;
            }

            decimal amount;
            if (map.Amount is { } amountCol)
            {
                var rawAmount = Field(amountCol).Trim();
                if (!StatementText.TryParseAmount(rawAmount, commaIsDecimal, out amount))
                {
                    Skip(rawAmount.Length == 0 ? "sem valor" : $"valor inválido ('{rawAmount}')");
                    continue;
                }
            }
            else
            {
                var rawCredit = Field(map.Credit!.Value).Trim();
                var rawDebit = Field(map.Debit!.Value).Trim();
                var hasCredit = StatementText.TryParseAmount(rawCredit, commaIsDecimal, out var credit);
                var hasDebit = StatementText.TryParseAmount(rawDebit, commaIsDecimal, out var debit);
                if (!hasCredit && !hasDebit)
                {
                    var raw = rawDebit.Length > 0 ? rawDebit : rawCredit;
                    Skip(raw.Length == 0 ? "sem valor" : $"valor inválido ('{raw}')");
                    continue;
                }
                amount = Math.Abs(credit) - Math.Abs(debit);
            }

            // Valor zero não muda o saldo; costuma ser linha de saldo ou valor exportado errado.
            if (amount == 0)
            {
                Skip("valor zerado");
                continue;
            }

            var description = string.Join(" - ", map.Descriptions
                .Select(c => Field(c).Trim())
                .Where(v => v.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase));

            result.Add(new ParsedTransaction(date, amount, description));
        }

        if (result.Count == 0)
        {
            var first = skipped.FirstOrDefault();
            throw new BusinessRuleException(first is null
                ? "O CSV tem as colunas certas, mas não tem nenhuma linha de lançamento."
                : $"O CSV tem as colunas certas, mas não consegui ler nenhuma linha (linha {first.Position}: {first.Reason}).");
        }
        return new ParsedStatement(result, skipped);
    }

    private static string DetectDelimiter(string line)
    {
        var candidates = new[] { ";", ",", "\t" };
        return candidates.OrderByDescending(d => line.Split(d).Length).First();
    }

    private static string[] SplitHeader(string line, string delimiter) =>
        line.Split(delimiter).Select(h => StatementText.Normalize(h.Trim().Trim('"'))).ToArray();

    private sealed record ColumnMap(int Date, int? Amount, int? Debit, int? Credit, int[] Descriptions)
    {
        public static ColumnMap? TryCreate(string[] h)
        {
            int? Find(Func<string, bool> match, params int?[] except)
            {
                for (var i = 0; i < h.Length; i++)
                    if (!except.Contains(i) && match(h[i])) return i;
                return null;
            }

            var date = Find(x => x == "data" || x == "date" || x.StartsWith("data ") || x.StartsWith("dt "));
            if (date is null) return null;

            var amount = Find(x => (x.StartsWith("valor") || x is "amount" or "value" or "quantia") && !x.Contains("saldo"), date);
            var debit = Find(x => x.Contains("debito") || x.StartsWith("saida"), date);
            var credit = Find(x => x.Contains("credito") || x.StartsWith("entrada"), date);
            if (amount is null && (debit is null || credit is null)) return null;

            var used = new[] { date, amount, debit, credit };
            var descriptions = DescriptionKeys
                .Select(key => Find(x => x.Contains(key), used))
                .Where(i => i is not null)
                .Select(i => i!.Value)
                .Distinct()
                .OrderBy(i => i) // na ordem do arquivo: "Histórico - Descrição"
                .ToArray();
            if (descriptions.Length == 0) return null;

            return new ColumnMap(date.Value, amount, debit, credit, descriptions);
        }
    }
}
