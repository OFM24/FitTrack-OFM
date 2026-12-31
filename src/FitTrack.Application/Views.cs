using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;

namespace FitTrack.Application;

public sealed record WeightView(decimal Value, WeightUnit Unit)
{
    public static WeightView? Of(Weight? weight) => weight is null ? null : new(weight.Value, weight.Unit);
}

public sealed record EffortView(decimal Value, EffortScale Scale)
{
    public static EffortView? Of(Rpe? effort) => effort is null ? null : new(effort.Value, effort.Scale);
}

public sealed record ExerciseView(
    Guid Id,
    string Name,
    MuscleGroup PrimaryMuscle,
    IReadOnlyList<MuscleGroup> SecondaryMuscles,
    Equipment Equipment,
    MovementPattern Pattern,
    LoadType LoadType,
    bool Global,
    bool Archived
)
{
    public static ExerciseView Of(Exercise e) =>
        new(e.Id, e.Name, e.PrimaryMuscle, e.SecondaryMuscles, e.Equipment, e.Pattern, e.LoadType, e.IsGlobal, e.ArchivedAt is not null);
}

public sealed record TargetView(int Sets, int? RepMin, int? RepMax, int? HoldSeconds, int RestSeconds)
{
    public static TargetView? Of(ExerciseTarget? t) => t is null ? null : new(t.Sets, t.RepMin, t.RepMax, t.HoldSeconds, t.RestSeconds);
}

public sealed record TemplateExerciseView(Guid ExerciseId, string Name, LoadType LoadType, bool Archived, TargetView Target, int? Superset);

public sealed record TemplateView(Guid Id, string Name, string? Notes, IReadOnlyList<TemplateExerciseView> Exercises);

public sealed record SetView(
    Guid Id,
    int Position,
    SetType Type,
    WeightView? Weight,
    int? Reps,
    int? Seconds,
    EffortView? Effort,
    string? Notes
)
{
    public static SetView Of(SetEntry s) =>
        new(s.Id, s.Position, s.Type, WeightView.Of(s.Weight), s.Reps?.Value, s.Duration?.Seconds, EffortView.Of(s.Effort), s.Notes);
}

public sealed record SuggestionView(OverloadAdvice Advice, WeightView? Weight, int? Reps, int? HoldSeconds, string Reason)
{
    public static SuggestionView? Of(OverloadSuggestion? s) =>
        s is null ? null : new(s.Advice, WeightView.Of(s.Weight), s.Reps, s.HoldSeconds, s.Reason);
}

/// <param name="Last">Sus series en la última sesión completada; solo mientras se entrena.</param>
public sealed record EntryView(
    Guid Id,
    Guid ExerciseId,
    string Name,
    MuscleGroup? PrimaryMuscle,
    LoadType LoadType,
    int Position,
    int? Superset,
    TargetView? Target,
    string? Notes,
    decimal Volume,
    IReadOnlyList<SetView> Sets,
    IReadOnlyList<SetView>? Last,
    SuggestionView? Suggestion
);

public sealed record MuscleVolume(MuscleGroup Muscle, decimal Volume)
{
    /// <summary>De más a menos, sin los que no se han trabajado.</summary>
    public static IReadOnlyList<MuscleVolume> Of(
        IReadOnlyList<WorkoutSession> sessions,
        IReadOnlyDictionary<Guid, Exercise> exercises,
        WeightUnit unit
    ) =>
        [
            .. VolumeCalculator
                .ByMuscle(sessions, exercises)
                .Where(m => m.Value > 0)
                .OrderByDescending(m => m.Value)
                .Select(m => new MuscleVolume(m.Key, Totals.In(unit, m.Value))),
        ];
}

/// <param name="Volume">En la unidad preferida, como todos los totales.</param>
public sealed record SessionView(
    Guid Id,
    string Name,
    DateTime StartedAt,
    DateTime? FinishedAt,
    WorkoutStatus Status,
    string? Notes,
    string? ReopenReason,
    WeightUnit Unit,
    decimal Volume,
    IReadOnlyList<MuscleVolume> Muscles,
    IReadOnlyList<EntryView> Entries,
    IReadOnlyList<RecordView> Records
);

public sealed record SessionSummary(
    Guid Id,
    string Name,
    DateTime StartedAt,
    DateTime? FinishedAt,
    WorkoutStatus Status,
    int Sets,
    decimal Volume,
    IReadOnlyList<string> Exercises
)
{
    public static SessionSummary Of(WorkoutSession s, IReadOnlyDictionary<Guid, Exercise> exercises, WeightUnit unit) =>
        new(
            s.Id,
            s.Name,
            s.StartedAt,
            s.FinishedAt,
            s.Status,
            s.Entries.Sum(e => e.Sets.Count),
            Totals.In(unit, VolumeCalculator.Of(s)),
            [.. s.Entries.Select(e => exercises.TryGetValue(e.ExerciseId, out var x) ? x.Name : "?")]
        );
}

public sealed record RecordView(
    RecordKind Kind,
    Guid? ExerciseId,
    string? ExerciseName,
    decimal Value,
    decimal? Previous,
    WeightUnit? Unit,
    DateTime AchievedAt,
    Guid SourceId
)
{
    public static RecordView Of(PersonalRecord r, IReadOnlyDictionary<Guid, Exercise> exercises, WeightUnit preferred)
    {
        WeightUnit? unit = r.Kind is RecordKind.MaxWeight or RecordKind.EstimatedOneRepMax or RecordKind.BestSetVolume ? preferred : null;
        decimal Convert(decimal value) => unit is { } u ? Totals.In(u, value) : value;
        return new(
            r.Kind,
            r.ExerciseId,
            r.ExerciseId is { } id && exercises.TryGetValue(id, out var x) ? x.Name : null,
            Convert(r.Value),
            r.PreviousValue is { } p ? Convert(p) : null,
            unit,
            r.AchievedAt,
            r.SourceId
        );
    }
}

public sealed record SplitView(int Number, decimal Meters, int Seconds, int PaceSeconds, int? AverageHeartRate);

/// <param name="HeartRateZone">De 1 a 5, si el perfil tiene zonas.</param>
public sealed record RunView(
    Guid Id,
    string Title,
    RunType Type,
    RunSource Source,
    string? ExternalActivityId,
    DateTime StartedAt,
    decimal Meters,
    int Seconds,
    int PaceSeconds,
    decimal? ElevationGain,
    int? AverageHeartRate,
    int? MaxHeartRate,
    int? HeartRateZone,
    int? PaceZone,
    string? Notes,
    IReadOnlyList<SplitView> Splits
)
{
    public static RunView Of(RunningActivity r, Domain.Athletes.AthleteProfile profile) =>
        new(
            r.Id,
            r.Title,
            r.Type,
            r.Source,
            r.ExternalActivityId,
            r.StartedAt,
            r.Distance.Meters,
            r.Duration.Seconds,
            Totals.Seconds(r.Pace),
            r.ElevationGainMeters,
            r.AverageHeartRate,
            r.MaxHeartRate,
            r.AverageHeartRate is { } hr ? profile.HeartRateZones?.ZoneOf(hr) : null,
            profile.PaceZones?.ZoneOf(r.Pace),
            r.Notes,
            [
                .. r.Splits.Select(s => new SplitView(
                    s.Number,
                    s.Distance.Meters,
                    s.Duration.Seconds,
                    Totals.Seconds(s.Pace),
                    s.AverageHeartRate
                )),
            ]
        );
}

internal static class Totals
{
    public static decimal In(WeightUnit unit, decimal kilograms) =>
        decimal.Round(Weight.FromKilograms(kilograms, unit), 1, MidpointRounding.AwayFromZero);

    public static int Seconds(Pace pace) => (int)decimal.Round(pace.SecondsPerKilometer, MidpointRounding.AwayFromZero);
}
