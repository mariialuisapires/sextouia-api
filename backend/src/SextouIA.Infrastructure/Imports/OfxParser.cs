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

    public IReadOnlyList<ParsedTransaction> Parse(byte[] content)
    {
        var text = StatementText.Decode(content);
        var blocks = TransactionBlock().Matches(text);
        if (blocks.Count == 0)
            throw new BusinessRuleException("Não encontrei transações neste OFX (blocos <STMTTRN>).");

        var result = new List<ParsedTransaction>(blocks.Count);
        foreach (Match block in blocks)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match f in Field().Matches(block.Groups[1].Value))
                fields.TryAdd(f.Groups[1].Value, WebUtility.HtmlDecode(f.Groups[2].Value.Trim()));

            // DTPOSTED: AAAAMMDD[HHMMSS[.XXX]][[-3:BRT]] → só a data interessa.
            if (!fields.TryGetValue("DTPOSTED", out var posted) || posted.Length < 8 ||
                !DateOnly.TryParseExact(posted[..8], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                continue;

            // OFX usa ponto, mas há bancos que mandam vírgula: o leitor de valor resolve os dois.
            if (!fields.TryGetValue("TRNAMT", out var rawAmount) ||
                !StatementText.TryParseAmount(rawAmount, commaIsDecimal: false, out var amount))
                continue;

            fields.TryGetValue("NAME", out var name);
            fields.TryGetValue("MEMO", out var memo);
            result.Add(new ParsedTransaction(date, amount, Describe(name, memo)));
        }

        if (result.Count == 0)
            throw new BusinessRuleException("O OFX tem transações, mas não consegui ler as datas e valores delas.");
        return result;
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
