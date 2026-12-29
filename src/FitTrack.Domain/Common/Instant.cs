namespace FitTrack.Domain.Common;

internal static class Instant
{
    /// <summary>Al segundo: lo que se lee de la base de datos debe ser idéntico a lo que se guardó.</summary>
    public static DateTime ToSecond(this DateTime value) => value.AddTicks(-(value.Ticks % TimeSpan.TicksPerSecond));
}
