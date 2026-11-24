using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using SextouIA.Application.Common;
using SextouIA.Application.Imports;
using SextouIA.Domain.Enums;

namespace SextouIA.Infrastructure.Imports;

/// <summary>
/// Lê OFX 1.x (SGML, sem tags de fechamento nos campos) e 2.x (XML), de conta ou de cartão.
/// Cada transação é um bloco &lt;STMTTRN&gt; com DTPOSTED, TRNAMT e NAME/MEMO.
/// </summary>
public partial class OfxParser : IStatementParser
{
    public TransactionSource Format => TransactionSource.Ofx;

    public bool CanParse(string fileName, byte[] content)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext is ".ofx" or ".qfx") return true;
        var head = Encoding.Latin1.GetString(content, 0, Math.Min(content.Length, 4096));
        return head.Contains("<OFX>", StringComparison.OrdinalIgnoreCase);
    }

    public ParsedStatement Parse(byte[] content)
    {
        var text = StatementText.Decode(content);
        var blocks = TransactionBlock().Matches(text);
        if (blocks.Count == 0)
            throw new BusinessRuleException("Não encontrei transações neste OFX (blocos <STMTTRN>).");

        var result = new List<ParsedTransaction>(blocks.Count);
        var skipped = new List<SkippedLine>();
        var position = 0;
        foreach (Match block in blocks)
        {
            position++; // ordem do lançamento no arquivo (1 = primeiro <STMTTRN>)
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match f in Field().Matches(block.Groups[1].Value))
                fields.TryAdd(f.Groups[1].Value, WebUtility.HtmlDecode(f.Groups[2].Value.Trim()));

            fields.TryGetValue("NAME", out var name);
            fields.TryGetValue("MEMO", out var memo);
            var description = Describe(name, memo);
            void Skip(string reason) => skipped.Add(new SkippedLine(position, reason, SkippedLine.Cut(description)));

            // DTPOSTED: AAAAMMDD[HHMMSS[.XXX]][[-3:BRT]] → só a data interessa.
            fields.TryGetValue("DTPOSTED", out var posted);
            if (posted is null || posted.Length < 8 ||
                !DateOnly.TryParseExact(posted[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                Skip(string.IsNullOrEmpty(posted) ? "sem data" : $"data inválida ('{posted}')");
                continue;
            }

            // OFX usa ponto, mas há bancos que mandam vírgula: o leitor de valor resolve os dois.
            fields.TryGetValue("TRNAMT", out var rawAmount);
            if (!StatementText.TryParseAmount(rawAmount, commaIsDecimal: false, out var amount))
            {
                Skip(string.IsNullOrEmpty(rawAmount) ? "sem valor" : $"valor inválido ('{rawAmount}')");
                continue;
            }

            if (amount == 0)
            {
                Skip("valor zerado");
                continue;
            }

            result.Add(new ParsedTransaction(date, amount, description));
        }

        if (result.Count == 0)
            throw new BusinessRuleException(
                $"O OFX tem transações, mas não consegui ler as datas e valores delas (lançamento {skipped[0].Position}: {skipped[0].Reason}).");
        return new ParsedStatement(result, skipped);
    }

    private static string Describe(string? name, string? memo)
    {
        name = name?.Trim();
        memo = memo?.Trim();
        if (string.IsNullOrEmpty(name)) return memo ?? "";
        if (string.IsNullOrEmpty(memo) || memo.Contains(name, StringComparison.OrdinalIgnoreCase)) return memo ?? name;
        if (name.Contains(memo, StringComparison.OrdinalIgnoreCase)) return name;
        return $"{name} - {memo}";
    }

    [GeneratedRegex(@"<STMTTRN>(.*?)(?=</STMTTRN>|<STMTTRN>|</BANKTRANLIST>|$)", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TransactionBlock();

    // Campo SGML (<TAG>valor até o fim da linha) ou XML (<TAG>valor</TAG>).
    [GeneratedRegex(@"<(\w+)>([^<\r\n]*)")]
    private static partial Regex Field();
}
