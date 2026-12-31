using FitTrack.Domain.Common;

namespace FitTrack.Domain.Running;

public enum RunSource
{
    Manual,
    Strava,
}

public enum RunType
{
    Easy,
    Intervals,
    LongRun,
    Race,
}

public sealed record RunningActivityLogged(Guid ActivityId, CoreUserId OwnerId) : IDomainEvent;

public sealed record RunningActivityDeleted(Guid ActivityId, CoreUserId OwnerId) : IDomainEvent;

public sealed record RunningActivityImportedFromStrava(Guid ActivityId, CoreUserId OwnerId, string ExternalActivityId) : IDomainEvent;

/// <param name="Duration">Tiempo en movimiento.</param>
public sealed record RunMetrics(
    DateTime StartedAt,
    Distance Distance,
    Duration Duration,
    decimal? ElevationGainMeters = null,
    int? AverageHeartRate = null,
    int? MaxHeartRate = null
)
{
    public DateTime StartedAt { get; } = StartedAt.ToSecond();
    public decimal? ElevationGainMeters { get; } =
        ElevationGainMeters is { } meters ? decimal.Round(meters, 1, MidpointRounding.AwayFromZero) : null;
}

public sealed record SplitData(Distance Distance, Duration Duration, int? AverageHeartRate = null);

public class RunSplit
{
    private RunSplit() { }

    internal RunSplit(int number, SplitData data) =>
        (Number, Distance, Duration, AverageHeartRate) = (number, data.Distance, data.Duration, data.AverageHeartRate);

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public int Number { get; private set; }
    public Distance Distance { get; private set; } = null!;
    public Duration Duration { get; private set; } = null!;
    public int? AverageHeartRate { get; private set; }
    public Pace Pace => new(Distance, Duration);
}

/// <summary>Carrera anotada a mano o importada de Strava. En las importadas, las métricas solo las cambia Strava.</summary>
public class RunningActivity : AggregateRoot
{
    public const int TitleMax = 150,
        MaxSplits = 500;
    private readonly List<RunSplit> _splits = [];

    private RunningActivity() { }

    public static RunningActivity LogManual(
        CoreUserId owner,
        string? title,
        RunType type,
        RunMetrics metrics,
        IReadOnlyList<SplitData> splits,
        string? notes,
        DateTime nowUtc
    )
    {
        var run = new RunningActivity { OwnerId = owner, Source = RunSource.Manual };
        run.Describe(title, type, notes);
        run.Measure(metrics, splits, nowUtc);
        run.Raise(new RunningActivityLogged(run.Id, owner));
        return run;
    }

    public static RunningActivity ImportFromStrava(
        CoreUserId owner,
        string externalId,
        string? title,
        RunType type,
        RunMetrics metrics,
        DateTime nowUtc
    )
    {
        var run = new RunningActivity
        {
            OwnerId = owner,
            Source = RunSource.Strava,
            ExternalActivityId = Text.Required(externalId, 40, "El identificador de Strava"),
        };
        run.Describe(title, type, null);
        run.Measure(metrics, [], nowUtc);
        run.Raise(new RunningActivityImportedFromStrava(run.Id, owner, run.ExternalActivityId));
        return run;
    }

    public CoreUserId OwnerId { get; private set; } = null!;
    public RunSource Source { get; private set; }

    /// <summary>Su identificador en Strava. Único por usuario.</summary>
    public string? ExternalActivityId { get; private set; }
    public string Title { get; private set; } = null!;
    public RunType Type { get; private set; }
    public DateTime StartedAt { get; private set; }
    public Distance Distance { get; private set; } = null!;
    public Duration Duration { get; private set; } = null!;
    public decimal? ElevationGainMeters { get; private set; }
    public int? AverageHeartRate { get; private set; }
    public int? MaxHeartRate { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>Ya se pidieron sus parciales a Strava.</summary>
    public bool SplitsRequested { get; private set; }

    /// <summary>Importada y borrada aquí. Se recuerda para no volver a traerla en la siguiente sincronización.</summary>
    public DateTime? DiscardedAt { get; private set; }
    public IReadOnlyList<RunSplit> Splits => [.. _splits.OrderBy(s => s.Number)];
    public Pace Pace => new(Distance, Duration);

    public void Describe(string? title, RunType type, string? notes)
    {
        if (!Enum.IsDefined(type))
            throw new DomainException("El tipo de carrera no es válido.");
        (Title, Type) = (Text.Optional(title, TitleMax, "El título") ?? "Carrera", type);
        Notes = Text.Optional(notes, 2000, "Las notas");
    }

    public void Correct(RunMetrics metrics, IReadOnlyList<SplitData> splits, DateTime nowUtc)
    {
        if (Source != RunSource.Manual)
            throw new DomainException("Los datos de una carrera importada se corrigen en Strava.");
        Measure(metrics, splits, nowUtc);
        Raise(new RunningActivityLogged(Id, OwnerId));
    }

    /// <summary>Vuelve a leerla de Strava. Conserva el tipo, el título y las notas, que se pueden haber cambiado aquí.</summary>
    /// <returns>False si no había cambiado nada.</returns>
    public bool Refresh(RunMetrics metrics, DateTime nowUtc)
    {
        if (Source != RunSource.Strava)
            throw new DomainException("La carrera no viene de Strava.");
        if (metrics == new RunMetrics(StartedAt, Distance, Duration, ElevationGainMeters, AverageHeartRate, MaxHeartRate))
            return false;
        Measure(metrics, [], nowUtc);
        SplitsRequested = false; // Los parciales anteriores ya no corresponden.
        Raise(new RunningActivityLogged(Id, OwnerId));
        return true;
    }

    public void AttachSplits(IReadOnlyList<SplitData> splits)
    {
        SplitsRequested = true;
        if (splits.Count == 0)
            return;
        Replace(splits);
        Raise(new RunningActivityLogged(Id, OwnerId));
    }

    /// <returns>True si además hay que borrarla; las de Strava solo se ocultan.</returns>
    public bool Delete(DateTime nowUtc)
    {
        Raise(new RunningActivityDeleted(Id, OwnerId));
        if (Source == RunSource.Manual)
            return true;
        DiscardedAt ??= nowUtc;
        return false;
    }

    private void Measure(RunMetrics m, IReadOnlyList<SplitData> splits, DateTime nowUtc)
    {
        if (m.StartedAt > nowUtc.AddMinutes(5))
            throw new DomainException("Una carrera no puede empezar en el futuro.");
        if (m.ElevationGainMeters is < 0 or > 20000)
            throw new DomainException("El desnivel positivo debe estar entre 0 y 20 000 m.");
        CheckHeartRate(m.AverageHeartRate);
        CheckHeartRate(m.MaxHeartRate);
        if (m.AverageHeartRate > m.MaxHeartRate)
            throw new DomainException("La frecuencia cardíaca media no puede superar a la máxima.");
        (StartedAt, Distance, Duration, ElevationGainMeters, AverageHeartRate, MaxHeartRate) = (
            m.StartedAt,
            m.Distance,
            m.Duration,
            m.ElevationGainMeters,
            m.AverageHeartRate,
            m.MaxHeartRate
        );
        Replace(splits);
    }

    private void Replace(IReadOnlyList<SplitData> splits)
    {
        if (splits.Count > MaxSplits)
            throw new DomainException($"Una carrera admite hasta {MaxSplits} parciales.");
        foreach (var split in splits)
            CheckHeartRate(split.AverageHeartRate);
        // El GPS y el redondeo de cada parcial no cuadran al metro.
        if (splits.Sum(s => s.Distance.Meters) > Distance.Meters * 1.02m + 50)
            throw new DomainException("Los parciales suman más distancia que la carrera.");
        _splits.Clear();
        _splits.AddRange(splits.Select((s, i) => new RunSplit(i + 1, s)));
    }

    private static void CheckHeartRate(int? value)
    {
        if (value is < 25 or > 250)
            throw new DomainException("La frecuencia cardíaca debe estar entre 25 y 250.");
    }
}
