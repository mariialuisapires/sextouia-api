using System.Globalization;
using System.Text;

namespace SextouIA.Infrastructure.Imports;

/// <summary>Utilitários comuns aos leitores de extrato (texto, valores e datas no jeito dos bancos brasileiros).</summary>
internal static class StatementText
{
    private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly Encoding Windows1252;

    static StatementText()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Windows1252 = Encoding.GetEncoding(1252);
    }

    /// <summary>
    /// Tenta UTF-8; se o arquivo não for UTF-8 válido, usa Windows-1252 (padrão de muitos OFX de bancos
    /// brasileiros, inclusive quando o cabeçalho diz outra coisa).
    /// </summary>
    public static string Decode(byte[] bytes)
    {
        try
        {
            var text = StrictUtf8.GetString(bytes);
            return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
        }
        catch (DecoderFallbackException)
        {
            return Windows1252.GetString(bytes);
        }
    }

    /// <summary>
    /// Lê valores como "1.234,56", "-12.50", "R$ 32,90", "(45,00)" ou "45,00-".
    /// </summary>
    /// <param name="commaIsDecimal">
    /// Dica para o caso ambíguo "1.234" (sem vírgula, 3 casas após o ponto): com true, o ponto é separador de milhar.
    /// </param>
    public static bool TryParseAmount(string? raw, bool commaIsDecimal, out decimal value)
    {
        value = 0;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var s = raw.Trim().Replace("R$", "", StringComparison.OrdinalIgnoreCase)
            .Replace(" ", "").Replace(" ", "");
        var negative = false;

        if (s.StartsWith('(') && s.EndsWith(')')) { negative = true; s = s[1..^1]; }
        if (s.EndsWith('-')) { negative = !negative; s = s[..^1]; }
        if (s.StartsWith('-')) { negative = !negative; s = s[1..]; }
        else if (s.StartsWith('+')) s = s[1..];
        if (s.Length == 0) return false;

        var commas = s.Count(c => c == ',');
        var dots = s.Count(c => c == '.');
        char? decimalSep;

        if (commas > 0 && dots > 0) decimalSep = s.LastIndexOf(',') > s.LastIndexOf('.') ? ',' : '.';
        else if (commas == 1) decimalSep = ',';
        else if (commas > 1) decimalSep = null; // "1,234,567" → milhares
        else if (dots > 1) decimalSep = null;   // "1.234.567" → milhares
        else if (dots == 1) decimalSep = commaIsDecimal && s.Length - s.IndexOf('.') - 1 == 3 ? null : '.';
        else decimalSep = null;

        var thousandsSep = decimalSep == ',' ? '.' : ',';
        var normalized = s.Replace(thousandsSep.ToString(), "");
        if (decimalSep is null) normalized = normalized.Replace(".", "").Replace(",", "");
        else if (decimalSep == ',') normalized = normalized.Replace(',', '.');

        if (!decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var parsed))
            return false;

        value = negative ? -parsed : parsed;
        return true;
    }

    private static readonly string[] DateFormats =
        ["dd/MM/yyyy", "d/M/yyyy", "dd/MM/yy", "yyyy-MM-dd", "dd-MM-yyyy", "yyyy/MM/dd", "dd.MM.yyyy"];

    /// <summary>Lê "11/11/2026", "2026-11-11", "11/11/26"... (ignora horário depois da data).</summary>
    public static bool TryParseDate(string? raw, out DateOnly date)
    {
        date = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var s = raw.Trim().Split(' ', 'T')[0];
        return DateOnly.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    /// <summary>Minúsculas, sem acentos e sem espaços repetidos (para comparar cabeçalhos e palavras-chave).</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.ToLowerInvariant(c));
        }
        return string.Join(' ', sb.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
