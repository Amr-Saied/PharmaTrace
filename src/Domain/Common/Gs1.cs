namespace PharmaTrace.Domain.Common;

/// <summary>GS1 is the organization that defines codes such as GTIN and GLN.</summary>
public static class Gs1
{
    /// <summary>The last digit of a GS1 number is calculated from the others, so most typing mistakes are found.</summary>
    public static bool HasCorrectCheckDigit(string digits) =>
        digits.Length > 1
        && digits.All(char.IsAsciiDigit)
        && CheckDigit(digits[..^1]) == digits[^1];

    /// <summary>
    /// From the right, multiply the digits by 3, 1, 3, 1... and add them.
    /// The check digit brings the sum up to the next multiple of 10.
    /// </summary>
    public static char CheckDigit(string digitsBefore)
    {
        var sum = 0;
        for (var index = 0; index < digitsBefore.Length; index++)
        {
            var fromRight = digitsBefore.Length - 1 - index;
            sum += (digitsBefore[index] - '0') * (fromRight % 2 == 0 ? 3 : 1);
        }

        return (char)('0' + (10 - sum % 10) % 10);
    }
}
