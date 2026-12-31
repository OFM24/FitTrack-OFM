using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Records;
using FitTrack.Domain.Workouts;

namespace FitTrack.Application;

public sealed record ProgressPoint(
    Guid SessionId,
    DateTime Date,
    decimal? MaxWeight,
    decimal? OneRepMax,
    decimal Volume,
    int? MaxReps,
    int? LongestHold
);

public sealed record ExerciseProgress(
    ExerciseView Exercise,
    WeightUnit Unit,
    IReadOnlyList<ProgressPoint> Points,
    IReadOnlyList<RecordView> Records,
    SuggestionView? Suggestion
);

public sealed record WeekSummary(DateOnly Monday, int Workouts, decimal Volume, int Runs, decimal Kilometers);

/// <param name="Muscles">Volumen de las últimas cuatro semanas.</param>
public sealed record Overview(
    WeightUnit Unit,
    IReadOnlyList<WeekSummary> Weeks,
    IReadOnlyList<MuscleVolume> Muscles,
    IReadOnlyList<RecordView> RecentRecords
);

/// <param name="IsRecord">Más peso que en todas las sesiones anteriores.</param>
public sealed record LiftPoint(DateTime Date, decimal Weight, bool IsRecord);

public sealed record LiftHistory(Guid ExerciseId, string Name, IReadOnlyList<LiftPoint> Points);

public sealed record LiftPaths(WeightUnit Unit, IReadOnlyList<LiftHistory> Lifts);

/// <param name="Current">La mejor de cada tipo y ejercicio.</param>
/// <param name="History">Todas, de la más reciente a la más antigua.</param>
public sealed record RecordBook(IReadOnlyList<RecordView> Current, IReadOnlyList<RecordView> History);

/// <summary>Evolución, volumen y récords.</summary>
public class Progress(
    IWorkoutRepository workouts,
    IRunRepository runs,
    IExerciseRepository exercises,
    IRecordRepository records,
    IAthleteRepository athletes,
    TimeProvider clock
)
{
    private const int Weeks = 8,
        MuscleWeeks = 4;

    public async Task<ExerciseProgress> OfExerciseAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default)
    {
        var exercise = await exercises.FindAsync(user, exerciseId, ct) ?? throw new NotFoundException("El ejercicio no existe.");
        var unit = (await athletes.GetAsync(user, ct)).PreferredUnit;
        var sessions = await workouts.CompletedWithAsync(user, exerciseId, ct);
        var points = new List<ProgressPoint>();
        foreach (var s in sessions)
        {
            var entries = s.Entries.Where(e => e.ExerciseId == exerciseId).ToList();
            var sets = entries.SelectMany(e => e.Sets).Where(x => x.IsEffective).ToList();
            if (sets.Count == 0)
                continue;
            points.Add(
                new(
                    s.Id,
                    s.StartedAt,
                    In(sets.Max(x => x.Weight?.Kilograms)),
                    In(sets.Max(OneRepMaxEstimator.Estimate)),
                    Totals.In(unit, entries.Sum(VolumeCalculator.Of)),
                    sets.Max(x => x.Reps?.Value),
                    sets.Max(x => x.Duration?.Seconds)
                )
            );
        }
        var last = sessions.LastOrDefault()?.Entries.LastOrDefault(e => e.ExerciseId == exerciseId && e.Sets.Count > 0);
        var names = new Dictionary<Guid, Exercise> { [exercise.Id] = exercise };
        var achieved = (await records.OfExerciseAsync(user, exerciseId, ct))
            .OrderByDescending(r => r.AchievedAt)
            .Select(r => RecordView.Of(r, names, unit));
        var suggestion = last is null ? null : ProgressiveOverload.Suggest(last, exercise);
        return new(ExerciseView.Of(exercise), unit, points, [.. achieved], SuggestionView.Of(suggestion));

        decimal? In(decimal? kilograms) => kilograms is { } kg ? Totals.In(unit, kg) : null;
    }

    /// <summary>El peso máximo de cada sesión en los levantamientos básicos. Omite los que no se han hecho.</summary>
    public async Task<LiftPaths> LiftsAsync(CoreUserId user, CancellationToken ct = default)
    {
        var unit = (await athletes.GetAsync(user, ct)).PreferredUnit;
        var basics = await exercises.GetAsync(user, BasicLifts.All, ct);
        var lifts = new List<LiftHistory>();
        foreach (var id in BasicLifts.All.Where(basics.ContainsKey))
        {
            var (points, best) = (new List<LiftPoint>(), 0m);
            foreach (var session in await workouts.CompletedWithAsync(user, id, ct))
            {
                var top = session
                    .Entries.Where(e => e.ExerciseId == id)
                    .SelectMany(e => e.Sets)
                    .Where(s => s.IsEffective)
                    .Max(s => s.Weight?.Kilograms)
                    ?? 0;
                if (top == 0)
                    continue;
                points.Add(new(session.StartedAt, Totals.In(unit, top), top > best));
                best = Math.Max(best, top);
            }
            if (points.Count > 0)
                lifts.Add(new(id, basics[id].Name, points));
        }
        return new(unit, lifts);
    }

    public async Task<RecordBook> RecordsAsync(CoreUserId user, CancellationToken ct = default)
    {
        var all = await ViewsAsync(user, await records.ListAsync(user, ct), ct);
        // Se deducen en orden de fecha: la última de cada tipo es la vigente.
        return new(
            [.. all.GroupBy(r => (r.Kind, r.ExerciseId)).Select(g => g.First()).OrderBy(r => r.ExerciseName).ThenBy(r => r.Kind)],
            all
        );
    }

    /// <param name="zone">Zona horaria del usuario: decide en qué semana cae cada entrenamiento.</param>
    public async Task<Overview> OverviewAsync(CoreUserId user, TimeZoneInfo zone, CancellationToken ct = default)
    {
        var unit = (await athletes.GetAsync(user, ct)).PreferredUnit;
        var now = clock.Now();
        var first = MondayOf(now, zone).AddDays(-7 * (Weeks - 1));
        // Un día de margen por la zona horaria.
        var range = new DateRange(DateTime.SpecifyKind(first.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc).AddDays(-1), now.AddDays(1));
        var sessions = (await workouts.CompletedAsync(user, range, ct)).ToLookup(s => MondayOf(s.StartedAt, zone));
        var activities = (await runs.InAsync(user, range, ct)).ToLookup(r => MondayOf(r.StartedAt, zone));
        var weeks = Enumerable.Range(0, Weeks).Select(i => first.AddDays(7 * i)).ToList();
        var recent = weeks.TakeLast(MuscleWeeks).SelectMany(w => sessions[w]).ToList();
        var used = await exercises.GetAsync(user, [.. recent.SelectMany(s => s.Entries).Select(e => e.ExerciseId).Distinct()], ct);
        var broken = (await records.ListAsync(user, ct))
            .Where(r => r.PreviousValue is not null)
            .OrderByDescending(r => r.AchievedAt)
            .Take(5);
        return new(unit, [.. weeks.Select(Summary)], MuscleVolume.Of(recent, used, unit), await ViewsAsync(user, [.. broken], ct));

        WeekSummary Summary(DateOnly week)
        {
            var volume = Totals.In(unit, sessions[week].Sum(VolumeCalculator.Of));
            var kilometers = decimal.Round(activities[week].Sum(r => r.Distance.Kilometers), 1);
            return new(week, sessions[week].Count(), volume, activities[week].Count(), kilometers);
        }
    }

    private async Task<IReadOnlyList<RecordView>> ViewsAsync(CoreUserId user, IReadOnlyList<PersonalRecord> list, CancellationToken ct)
    {
        var unit = (await athletes.GetAsync(user, ct)).PreferredUnit;
        var used = await exercises.GetAsync(user, [.. list.Select(r => r.ExerciseId).OfType<Guid>().Distinct()], ct);
        return [.. list.OrderByDescending(r => r.AchievedAt).ThenBy(r => r.Kind).Select(r => RecordView.Of(r, used, unit))];
    }

    private static DateOnly MondayOf(DateTime utc, TimeZoneInfo zone)
    {
        var day = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone));
        return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
    }
}
