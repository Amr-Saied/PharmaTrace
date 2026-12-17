namespace PharmaTrace.Domain.Serialization;

public enum BoxStatus
{
    /// <summary>The serial exists, but the line has not printed and checked the box yet.</summary>
    SerialReserved = 1,
}

/// <summary>One medicine box. The product and serial together are unique forever.</summary>
public sealed class Box
{
    // Boxes are saved in bulk (see BoxBulkInsert). EF Core only reads them.
    private Box() => Serial = "";

    /// <summary>A number from the database and not a Guid, because this table gets very many rows.</summary>
    public long Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid BatchId { get; private set; }

    public string Serial { get; private set; }

    public BoxStatus Status { get; private set; }
}
