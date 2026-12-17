namespace PharmaTrace.Application.Common;

public static class TimeExtensions
{
    /// <summary>The date now, in UTC.</summary>
    public static DateOnly Today(this TimeProvider time) => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
