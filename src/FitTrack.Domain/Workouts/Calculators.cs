using FitTrack.Domain.Exercises;

namespace FitTrack.Domain.Workouts;

/// <summary>Repetición máxima estimada (1RM) con la fórmula de Epley: peso × (1 + repeticiones / 30).</summary>
public static class OneRepMaxEstimator
{
    /// <summary>Con más repeticiones la fórmula exagera: no se estima.</summary>
    public const int MaxReliableReps = 12;

    /// <summary>En kilogramos, o null si la serie no permite estimarla.</summary>
    public static decimal? Estimate(SetEntry set) =>
        set.IsEffective && set is { Weight.Kilograms: > 0 and var kg, Reps.Value: var reps } ? Estimate(kg, reps) : null;

    public static decimal? Estimate(decimal kilograms, int reps) =>
        kilograms <= 0 || reps is < 1 or > MaxReliableReps ? null
        : reps == 1 ? kilograms
        : decimal.Round(kilograms * (1 + reps / 30m), 2, MidpointRounding.AwayFromZero);
}

/// <summary>
/// Volumen: peso × repeticiones, en kilogramos y sin las series de calentamiento. Del peso corporal solo cuenta el lastre.
/// </summary>
public static class VolumeCalculator
{
    public static decimal Of(SetEntry set) =>
        set.Type != SetType.Warmup && set is { Weight: { } weight, Reps: { } reps } ? weight.Kilograms * reps.Value : 0;

    public static decimal Of(ExerciseEntry entry) => entry.Sets.Sum(Of);

    public static decimal Of(WorkoutSession session) => session.Entries.Sum(Of);

    /// <summary>Todo el volumen se atribuye al músculo principal: así la suma de los grupos es la de las sesiones.</summary>
    public static IReadOnlyDictionary<MuscleGroup, decimal> ByMuscle(
        IEnumerable<WorkoutSession> sessions,
        IReadOnlyDictionary<Guid, Exercise> exercises
    ) =>
        sessions
            .SelectMany(s => s.Entries)
            .Where(e => exercises.ContainsKey(e.ExerciseId))
            .GroupBy(e => exercises[e.ExerciseId].PrimaryMuscle)
            .ToDictionary(g => g.Key, g => g.Sum(Of));
}
