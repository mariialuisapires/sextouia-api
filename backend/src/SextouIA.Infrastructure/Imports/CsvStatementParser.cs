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

    public IReadOnlyList<ParsedTransaction> Parse(byte[] content)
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
            return ReadRows(body, delimiter, map);
        }

        throw new BusinessRuleException(
            "Não reconheci as colunas do CSV. Ele precisa ter colunas de data, descrição e valor (ou débito/crédito).");
    }

    private static List<ParsedTransaction> ReadRows(string body, string delimiter, ColumnMap map)
    {
        // CsvHelper 34: padrões já aceitam linhas com nº diferente de colunas, campo faltando (vazio)
        // e aspas mal fechadas (recupera), o que é comum em extratos exportados por bancos.
        var options = new CsvReaderOptions
        {
            Separator = delimiter[0],
            HasHeader = true,
            TrimWhitespace = true,
        };

        // Com ";" os valores costumam vir no formato brasileiro (1.234,56).
        var commaIsDecimal = delimiter != ",";
        var result = new List<ParsedTransaction>();

        using var csv = CsvReader.Create(new StringReader(body), options);
        while (csv.Read())
        {
            string Field(int index) => index < csv.FieldCount ? csv.GetString(index) : "";

            // Linhas de saldo/rodapé não têm data válida: são ignoradas.
            if (!StatementText.TryParseDate(Field(map.Date), out var date)) continue;

            decimal amount;
            if (map.Amount is { } amountCol)
            {
                if (!StatementText.TryParseAmount(Field(amountCol), commaIsDecimal, out amount)) continue;
            }
            else
            {
                StatementText.TryParseAmount(Field(map.Credit!.Value), commaIsDecimal, out var credit);
                StatementText.TryParseAmount(Field(map.Debit!.Value), commaIsDecimal, out var debit);
                amount = Math.Abs(credit) - Math.Abs(debit);
            }

            var description = string.Join(" - ", map.Descriptions
                .Select(c => Field(c).Trim())
                .Where(v => v.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase));

            result.Add(new ParsedTransaction(date, amount, description));
        }

        if (result.Count == 0)
            throw new BusinessRuleException("O CSV tem as colunas certas, mas não consegui ler nenhuma linha (confira datas e valores).");
        return result;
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
