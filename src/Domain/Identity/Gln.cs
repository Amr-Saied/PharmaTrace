namespace PharmaTrace.Domain.Identity;

/// <summary>GLN: the 13-digit GS1 code of a location. The last digit is calculated from the other 12.</summary>
public static class Gln
{
    public const int Length = 13;

    public static bool IsValid(string? value)
    {
        if (value is not { Length: Length } || !value.All(char.IsAsciiDigit))
        {
            return false;
        }

        // GS1 rule: multiply the first 12 digits by 1, 3, 1, 3... and add them.
        // The last digit brings the sum up to the next multiple of 10.
        var sum = 0;
        for (var index = 0; index < Length - 1; index++)
        {
            sum += (value[index] - '0') * (index % 2 == 0 ? 1 : 3);
        }

        return (10 - sum % 10) % 10 == value[^1] - '0';
    }
}
