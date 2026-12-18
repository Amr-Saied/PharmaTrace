namespace PharmaTrace.Domain.Serialization;

public enum BoxStatus
{
    /// <summary>The serial exists, but the line has not printed and checked the box yet.</summary>
    SerialReserved = 1,

    /// <summary>The camera read the code. The box is a real, good box now.</summary>
    Commissioned = 2,

    /// <summary>The camera refused the box. Its serial is never used again.</summary>
    Rejected = 3,

    /// <summary>The box is in a closed carton.</summary>
    Packed = 4,
}

public enum CheckOutcome
{
    Recorded,

    /// <summary>The same result arrived again. Nothing changes.</summary>
    AlreadyRecorded,

    /// <summary>The box already has the other result. The first one stays.</summary>
    DifferentResult,
}

/// <summary>One medicine box. The product and serial together are unique forever.</summary>
public sealed class Box
{
    public Box(Guid productId, Guid batchId, string serial)
    {
        ProductId = productId;
        BatchId = batchId;
        Serial = serial;
        Status = BoxStatus.SerialReserved;
    }

    /// <summary>A number from the database and not a Guid, because this table gets very many rows.</summary>
    public long Id { get; private set; }

    public Guid ProductId { get; private set; }

    public Guid BatchId { get; private set; }

    public string Serial { get; private set; }

    public BoxStatus Status { get; private set; }

    /// <summary>When the camera of the line checked the box.</summary>
    public DateTimeOffset? CheckedAt { get; private set; }

    /// <summary>The carton that has the box, open or closed. A box is in at most one carton.</summary>
    public Guid? CartonId { get; private set; }

    /// <summary>Only a good box that is in no carton can go in.</summary>
    public bool CanGoIntoCarton => Status is BoxStatus.Commissioned && CartonId is null;

    public void PutInCarton(Guid cartonId)
    {
        if (!CanGoIntoCarton)
        {
            throw new InvalidOperationException("Only a good box that is in no carton can go into a carton.");
        }

        CartonId = cartonId;
    }

    /// <summary>Only from an open carton: the box is still Commissioned there.</summary>
    public void TakeOutOfCarton(Guid cartonId)
    {
        if (CartonId != cartonId || Status is not BoxStatus.Commissioned)
        {
            throw new InvalidOperationException("The box is not in this open carton.");
        }

        CartonId = null;
    }

    /// <summary>Only the first result of the camera counts, so a repeated message is safe.</summary>
    public CheckOutcome RecordCheck(bool isGood, DateTimeOffset checkedAt)
    {
        if (Status is not BoxStatus.SerialReserved)
        {
            // A good box can move on later, for example into a carton. Only Rejected means "bad".
            var wasGood = Status is not BoxStatus.Rejected;
            return wasGood == isGood ? CheckOutcome.AlreadyRecorded : CheckOutcome.DifferentResult;
        }

        Status = isGood ? BoxStatus.Commissioned : BoxStatus.Rejected;
        CheckedAt = checkedAt;
        return CheckOutcome.Recorded;
    }
}
