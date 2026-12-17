namespace PharmaTrace.Application.Common;

public enum SaveStatus
{
    Saved,

    /// <summary>A unique value, such as a GTIN, already exists.</summary>
    AlreadyExists,

    /// <summary>Another user changed the same row a moment ago.</summary>
    ChangedByAnother,
}
