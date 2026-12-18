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

    public static bool IsValid(string? value) => value is { Length: Length } && Gs1.HasCorrectCheckDigit(value);
}
