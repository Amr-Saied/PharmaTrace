namespace PharmaTrace.Domain.Common;

/// <summary>What happened to the boxes, cartons and pallets of a trace event.</summary>
public enum TraceEventType
{
    /// <summary>Boxes went into a carton, or cartons onto a pallet, and it was closed.</summary>
    Aggregation = 1,

    /// <summary>Pallets and loose cartons left a location with a shipment.</summary>
    Shipping = 2,

    /// <summary>Pallets and loose cartons arrived at their destination.</summary>
    Receiving = 3,
}
