namespace PharmaTrace.Domain.Common;

/// <summary>SSCC: the 18-digit GS1 code of a carton or a pallet.</summary>
public static class Sscc
{
    public const int Length = 18;

    /// <summary>
    /// An extension digit (0 to 9, chosen by the company), the GS1 prefix of the company, its own number,
    /// and a check digit. The number fills the digits that the prefix leaves free.
    /// </summary>
    public static string Create(char extensionDigit, string gs1Prefix, long number)
    {
        if (!char.IsAsciiDigit(extensionDigit))
        {
            throw new ArgumentException("The extension digit must be a digit.", nameof(extensionDigit));
        }

        var free = Length - 2 - gs1Prefix.Length;
        if (number < 0 || number >= (long)Math.Pow(10, free))
        {
            throw new ArgumentOutOfRangeException(nameof(number), $"The prefix leaves only {free} digits for the number.");
        }

        var digits = $"{extensionDigit}{gs1Prefix}{number.ToString($"D{free}", null)}";
        return digits + Gs1.CheckDigit(digits);
    }

    /// <summary>
    /// Reads the code of a label: "(00)" or "00" and 18 digits, or only the 18 digits.
    /// Spaces are allowed, because screens show groups of six. Returns null for anything else.
    /// </summary>
    public static string? Read(string? text)
    {
        var code = (text ?? "").Replace(" ", "", StringComparison.Ordinal);

        // A scanner can put "]C1" (the barcode type of a carton label) or "]d2" in front.
        if (code.Length > 3 && code[0] == ']')
        {
            code = code[3..];
        }

        if (code.StartsWith("(00)", StringComparison.Ordinal))
        {
            code = code[4..];
        }
        else if (code.Length == Length + 2 && code.StartsWith("00", StringComparison.Ordinal))
        {
            code = code[2..];
        }

        return IsValid(code) ? code : null;
    }

    public static bool IsValid(string? value) => value is { Length: Length } && Gs1.HasCorrectCheckDigit(value);
}
