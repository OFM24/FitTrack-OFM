using FitTrack.Domain.Exercises;
using FitTrack.Domain.Running;
using FitTrack.Domain.Workouts;

namespace FitTrack.Domain.Records;

/// <summary>
/// Deduce los récords de todo el historial, en orden de fecha. Al no depender de lo ya guardado, el resultado es correcto
/// aunque se corrija una sesión, se borre una carrera o se anote algo atrasado.
/// </summary>
public static class PersonalRecordDetector
{
    public static readonly IReadOnlyDictionary<RecordKind, decimal> RunningDistances = new Dictionary<RecordKind, decimal>
    {
        [RecordKind.Fastest1K] = 1000m,
        [RecordKind.Fastest5K] = 5000m,
        [RecordKind.Fastest10K] = 10000m,
        [RecordKind.FastestHalfMarathon] = 21097.5m,
    };

    public static IReadOnlyList<RecordMark> ForExercise(Guid exerciseId, IEnumerable<WorkoutSession> sessions)
    {
        var history = sessions
            .Where(s => s.Status == WorkoutStatus.Completed)
            .OrderBy(s => s.StartedAt)
            .ThenBy(s => s.Id)
            .Select(s => (s.Id, s.StartedAt, Entries: s.Entries.Where(e => e.ExerciseId == exerciseId).ToList()))
            .Where(s => s.Entries.Count > 0)
            .ToList();
        return
        [
            .. Enum.GetValues<RecordKind>()
                .Where(k => !RunningDistances.ContainsKey(k))
                .SelectMany(kind =>
                    Progression(kind, exerciseId, history.Select(s => (s.Id, s.StartedAt, Best(kind, s.Entries))), lowerIsBetter: false)
                ),
        ];
    }

    public static IReadOnlyList<RecordMark> ForRunning(IEnumerable<RunningActivity> runs)
    {
        var history = runs.OrderBy(r => r.StartedAt).ThenBy(r => r.Id).ToList();
        return
        [
            .. RunningDistances.SelectMany(d =>
                Progression(
                    d.Key,
                    null,
                    history.Select(r => (r.Id, r.StartedAt, (decimal?)BestEffort.Seconds(r, d.Value))),
                    lowerIsBetter: true
                )
            ),
        ];
    }

    private static decimal? Best(RecordKind kind, List<ExerciseEntry> entries)
    {
        var best = entries
            .SelectMany(e => e.Sets.Where(s => s.IsEffective).Select(s => (e.LoadType, Set: s)))
            .Max(x =>
                kind switch
                {
                    RecordKind.MaxWeight => x.Set.Weight?.Kilograms,
                    RecordKind.EstimatedOneRepMax => OneRepMaxEstimator.Estimate(x.Set),
                    RecordKind.BestSetVolume => VolumeCalculator.Of(x.Set),
                    RecordKind.MostReps => x.LoadType == LoadType.Bodyweight ? x.Set.Reps?.Value : null,
                    RecordKind.LongestHold => (decimal?)x.Set.Duration?.Seconds,
                    _ => null,
                }
            );
        return best > 0 ? decimal.Round(best.Value, 2, MidpointRounding.AwayFromZero) : null;
    }

    private static IEnumerable<RecordMark> Progression(
        RecordKind kind,
        Guid? exerciseId,
        IEnumerable<(Guid Id, DateTime At, decimal? Value)> marks,
        bool lowerIsBetter
    )
    {
        decimal? best = null;
        foreach (var (id, at, value) in marks)
        {
            if (value is not { } v || (best is { } b && (lowerIsBetter ? v >= b : v <= b)))
                continue;
            yield return new(kind, exerciseId, v, best, at, id);
            best = v;
        }
    }
}
