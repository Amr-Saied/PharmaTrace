using PharmaTrace.Domain.Common;

namespace PharmaTrace.Domain.Identity;

/// <summary>GLN: the 13-digit GS1 code of a location.</summary>
public static class Gln
{
    public const int Length = 13;

    public static bool IsValid(string? value) =>
        value is { Length: Length } && Gs1.HasCorrectCheckDigit(value);
}
