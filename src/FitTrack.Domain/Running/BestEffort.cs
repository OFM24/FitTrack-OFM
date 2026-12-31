namespace FitTrack.Domain.Running;

/// <summary>Mejor tiempo sobre una distancia dentro de una carrera más larga.</summary>
public static class BestEffort
{
    /// <summary>
    /// Con parciales, el tramo más rápido suponiendo ritmo constante en cada uno; sin ellos, el ritmo medio de toda la carrera.
    /// </summary>
    /// <returns>Segundos, o null si la carrera no llega a esa distancia.</returns>
    public static int? Seconds(RunningActivity run, decimal meters)
    {
        if (run.Distance.Meters < meters)
            return null;
        var points = Points(run);
        var total = points[^1].Meters;
        // La función es lineal a trozos: el mínimo está donde el tramo empieza o acaba en un parcial.
        var starts = points.SelectMany(p => new[] { p.Meters, p.Meters - meters }).Where(m => m >= 0 && m + meters <= total);
        return (int)Math.Ceiling(starts.Min(m => TimeAt(points, m + meters) - TimeAt(points, m)));
    }

    private static List<(decimal Meters, decimal Seconds)> Points(RunningActivity run)
    {
        List<(decimal Meters, decimal Seconds)> points = [(0, 0)];
        // Unos parciales que no cubren la carrera no dicen qué pasó en el resto.
        var complete = run.Splits.Sum(s => s.Distance.Meters) >= run.Distance.Meters * 0.98m;
        if (!complete)
            return [(0, 0), (run.Distance.Meters, run.Duration.Seconds)];
        foreach (var split in run.Splits)
            points.Add((points[^1].Meters + split.Distance.Meters, points[^1].Seconds + split.Duration.Seconds));
        // Los parciales pueden sumar algo menos que el total: el resto se completa al ritmo medio.
        if (points[^1].Meters < run.Distance.Meters)
            points.Add(
                (
                    run.Distance.Meters,
                    points[^1].Seconds + (run.Distance.Meters - points[^1].Meters) * run.Duration.Seconds / run.Distance.Meters
                )
            );
        return points;
    }

    private static decimal TimeAt(List<(decimal Meters, decimal Seconds)> points, decimal meters)
    {
        var i = points.FindIndex(1, p => p.Meters >= meters);
        var (from, to) = (points[i - 1], points[i]);
        return from.Seconds + (to.Seconds - from.Seconds) * (meters - from.Meters) / (to.Meters - from.Meters);
    }
}
