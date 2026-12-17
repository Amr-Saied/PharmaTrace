using PharmaTrace.Domain.Common;

namespace PharmaTrace.Domain.Catalog;

/// <summary>GTIN: the GS1 code of a product. It is always saved with 14 digits, as in the DataMatrix.</summary>
public static class Gtin
{
    public const int Length = 14;

    /// <summary>
    /// A normal barcode shows 13 digits. With a zero in front it is the same GTIN with 14 digits.
    /// Returns null if the code is wrong.
    /// </summary>
    public static string? Normalize(string? value)
    {
        var digits = value?.Trim();

        return digits is { Length: Length or Length - 1 } && Gs1.HasCorrectCheckDigit(digits)
            ? digits.PadLeft(Length, '0')
            : null;
    }
}
