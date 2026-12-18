using System.Text.RegularExpressions;

namespace PharmaTrace.Domain.Common;

/// <summary>What a scanner or a person sends: the text of a box DataMatrix, or only the serial.</summary>
/// <param name="Gtin">Null when only a serial was typed.</param>
public sealed partial record ScannedCode(string? Gtin, string Serial)
{
    /// <summary>The separator between GS1 fields of variable length. A scanner sends it as character 29.</summary>
    private const char GroupSeparator = '\u001d';

    /// <summary>Reads "(01)…(21)…", the raw GS1 text of a scanner, or a serial. Returns null for anything else.</summary>
    public static ScannedCode? Read(string? text)
    {
        var code = text?.Trim() ?? "";

        // Some scanners put "]d2" (DataMatrix) or "]C1" (GS1-128) in front.
        if (code.Length > 3 && code[0] == ']')
        {
            code = code[3..];
        }

        if (code.StartsWith('('))
        {
            return FromFields(Brackets().Matches(code).ToDictionary(
                match => match.Groups["ai"].Value, match => match.Groups["value"].Value));
        }

        if (code.StartsWith("01", StringComparison.Ordinal) && code.Length > 16)
        {
            return FromFields(ReadElementString(code));
        }

        return SerialPattern().IsMatch(code) ? new ScannedCode(null, code.ToUpperInvariant()) : null;
    }

    private static ScannedCode? FromFields(Dictionary<string, string>? fields) =>
        fields is not null
        && fields.TryGetValue("01", out var gtin) && gtin.Length == 14 && Gs1.HasCorrectCheckDigit(gtin)
        && fields.TryGetValue("21", out var serial) && SerialPattern().IsMatch(serial)
            ? new ScannedCode(gtin, serial.ToUpperInvariant())
            : null;

    /// <summary>
    /// "01" and "17" have a fixed length. "10" and "21" end at a separator or at the end of the text.
    /// </summary>
    private static Dictionary<string, string>? ReadElementString(string code)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        var position = 0;
        while (position + 2 <= code.Length)
        {
            var ai = code.Substring(position, 2);
            position += 2;
            int end;
            switch (ai)
            {
                case "01":
                    end = position + 14;
                    break;
                case "17":
                    end = position + 6;
                    break;
                case "10" or "21":
                    end = code.IndexOf(GroupSeparator, position);
                    end = end < 0 ? code.Length : end;
                    break;
                default:
                    return null;
            }

            if (end > code.Length)
            {
                return null;
            }

            fields[ai] = code[position..end];
            position = end < code.Length && code[end] == GroupSeparator ? end + 1 : end;
        }

        return fields;
    }

    [GeneratedRegex(@"\((?<ai>\d{2})\)(?<value>[^(]*)")]
    private static partial Regex Brackets();

    // GS1 allows 1 to 20 letters and digits. Our own serials have 12.
    [GeneratedRegex("^[A-Za-z0-9]{1,20}$")]
    private static partial Regex SerialPattern();
}
