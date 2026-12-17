using System.Security.Cryptography;
using System.Text;

namespace PharmaTrace.LineSimulator;

/// <summary>
/// Decides from the serial if a box is good. The same box always gets the same answer,
/// so it is safe to stop the line and print some boxes again.
/// </summary>
internal static class Camera
{
    public static bool IsGood(string serial, int badPercent) => !IsIn(badPercent, "camera", serial);

    public static bool IsSentTwice(string serial, int duplicatePercent) => IsIn(duplicatePercent, "network", serial);

    /// <summary>The use keeps the two answers apart. Without it, all bad boxes would also be sent twice.</summary>
    private static bool IsIn(int percent, string use, string serial) =>
        BitConverter.ToUInt32(SHA256.HashData(Encoding.UTF8.GetBytes(use + serial))) % 100 < percent;
}
