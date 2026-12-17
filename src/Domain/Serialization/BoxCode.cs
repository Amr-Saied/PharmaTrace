using System.Globalization;

namespace PharmaTrace.Domain.Serialization;

/// <summary>The text inside the DataMatrix of a box, in the GS1 format.</summary>
public static class BoxCode
{
    /// <summary>
    /// 01 is the GTIN, 17 the expiry date (YYMMDD), 10 the batch number and 21 the serial.
    /// The brackets are only for people. The barcode library replaces them with the GS1 separators.
    /// </summary>
    public static string Create(string gtin, DateOnly expiryDate, string batchNumber, string serial) =>
        $"(01){gtin}(17){expiryDate.ToString("yyMMdd", CultureInfo.InvariantCulture)}(10){batchNumber}(21){serial}";
}
