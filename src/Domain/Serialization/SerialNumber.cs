using System.Security.Cryptography;

namespace PharmaTrace.Domain.Serialization;

/// <summary>The unique number of one box. It is random, so nobody can guess the next one.</summary>
public static class SerialNumber
{
    /// <summary>GS1 allows at most 20 characters. With 12 there are more than 700,000,000,000,000,000 serials.</summary>
    public const int Length = 12;

    /// <summary>No 0, O, 1, I and L, because people mix them up.</summary>
    public const string Characters = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <summary>
    /// Creates serials that are all different from each other. Only the database can check them
    /// against the serials that are already saved.
    /// </summary>
    public static IReadOnlyCollection<string> CreateMany(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var serials = new HashSet<string>(count, StringComparer.Ordinal);
        while (serials.Count < count)
        {
            // Not the Random class: its next number can be calculated from the ones before.
            serials.Add(RandomNumberGenerator.GetString(Characters, Length));
        }

        return serials;
    }
}
