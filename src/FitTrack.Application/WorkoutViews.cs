using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Records;
using FitTrack.Domain.Workouts;

namespace FitTrack.Application;

/// <summary>Las sesiones tal como se enseñan. Solo lee: los cambios son de <see cref="WorkoutTracking"/>.</summary>
public class WorkoutViews(
    IWorkoutRepository workouts,
    IExerciseRepository exercises,
    IRecordRepository records,
    IAthleteRepository athletes
)
{
    public async Task<SessionView?> ActiveAsync(CoreUserId user, CancellationToken ct = default) =>
        await workouts.FindActiveAsync(user, ct) is { } session ? await OfAsync(user, session, ct) : null;

    public async Task<SessionView> GetAsync(CoreUserId user, Guid id, CancellationToken ct = default) =>
        await OfAsync(user, await workouts.GetAsync(user, id, ct), ct);

    public async Task<IReadOnlyList<SessionSummary>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default)
    {
        var profile = await athletes.GetAsync(user, ct);
        var sessions = await workouts.HistoryAsync(user, Math.Max(0, skip), Math.Clamp(take, 1, 100), ct);
        var used = await UsedAsync(user, sessions, ct);
        return [.. sessions.Select(s => SessionSummary.Of(s, used, profile.PreferredUnit))];
    }

    /// <summary>Se rehace con cada serie que se anota: el número de consultas no depende de cuántos ejercicios tenga.</summary>
    public async Task<SessionView> OfAsync(CoreUserId user, WorkoutSession session, CancellationToken ct = default)
    {
        var unit = (await athletes.GetAsync(user, ct)).PreferredUnit;
        var used = await UsedAsync(user, [session], ct);
        var last =
            session.Status == WorkoutStatus.InProgress
                ? await workouts.LastEntriesAsync(user, [.. used.Keys], ct)
                : new Dictionary<Guid, ExerciseEntry>();
        var achieved = session.Status == WorkoutStatus.Completed ? await records.OfSourceAsync(user, session.Id, ct) : [];
        return View(session, unit, used, last, achieved);
    }

    private Task<IReadOnlyDictionary<Guid, Exercise>> UsedAsync(
        CoreUserId user,
        IEnumerable<WorkoutSession> sessions,
        CancellationToken ct
    ) => exercises.GetAsync(user, [.. sessions.SelectMany(s => s.Entries).Select(e => e.ExerciseId).Distinct()], ct);

    private static SessionView View(
        WorkoutSession session,
        WeightUnit unit,
        IReadOnlyDictionary<Guid, Exercise> used,
        IReadOnlyDictionary<Guid, ExerciseEntry> last,
        IReadOnlyList<PersonalRecord> achieved
    )
    {
        return new(
            session.Id,
            session.Name,
            session.StartedAt,
            session.FinishedAt,
            session.Status,
            session.Notes,
            session.ReopenReason,
            unit,
            Totals.In(unit, VolumeCalculator.Of(session)),
            MuscleVolume.Of([session], used, unit),
            [.. session.Entries.Select(e => View(e, unit, used[e.ExerciseId], last.GetValueOrDefault(e.ExerciseId)))],
            [.. achieved.Select(r => RecordView.Of(r, used, unit))]
        );
    }

    private static EntryView View(ExerciseEntry entry, WeightUnit unit, Exercise exercise, ExerciseEntry? last)
    {
        var suggestion = last is null ? null : ProgressiveOverload.Suggest(last, exercise, entry.Target?.Reps);
        return new(
            entry.Id,
            entry.ExerciseId,
            exercise.Name,
            exercise.PrimaryMuscle,
            entry.LoadType,
            entry.Position,
            entry.Superset,
            TargetView.Of(entry.Target),
            entry.Notes,
            Totals.In(unit, VolumeCalculator.Of(entry)),
            [.. entry.Sets.Select(SetView.Of)],
            last is null ? null : [.. last.Sets.Select(SetView.Of)],
            SuggestionView.Of(suggestion)
        );
    }
}
