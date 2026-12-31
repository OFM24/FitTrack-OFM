using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Workouts;

namespace FitTrack.Application;

public sealed record StartData(Guid? TemplateId = null, string? Name = null, DateTime? StartedAt = null);

public sealed record SetRequest(
    SetType Type,
    WeightView? Weight = null,
    int? Reps = null,
    int? Seconds = null,
    EffortView? Effort = null,
    string? Notes = null
)
{
    internal SetData ToData() =>
        new(
            Type,
            Weight is { } w ? new Weight(w.Value, w.Unit) : null,
            Reps is { } r ? new Repetitions(r) : null,
            Seconds is { } s ? new Duration(s) : null,
            Effort is { } e ? new Rpe(e.Value, e.Scale) : null,
            Notes
        );
}

/// <summary>Una sesión de principio a fin. Cada cambio se guarda al momento: se puede seguir desde otro dispositivo.</summary>
public class WorkoutTracking(
    IWorkoutRepository workouts,
    ITemplateRepository templates,
    IExerciseRepository exercises,
    WorkoutViews views,
    IUnitOfWork unit,
    TimeProvider clock
)
{
    public async Task<SessionView> StartAsync(CoreUserId user, StartData data, CancellationToken ct = default)
    {
        await EnsureNoneActiveAsync(user, ct);
        var now = clock.Now();
        var startedAt = data.StartedAt ?? now;
        WorkoutSession session;
        if (data.TemplateId is { } id)
        {
            var template = await templates.FindAsync(user, id, ct) ?? throw new NotFoundException("La rutina no existe.");
            session = WorkoutSession.StartFrom(
                template,
                user,
                await exercises.GetAsync(user, [.. template.Exercises.Select(e => e.ExerciseId).Distinct()], ct),
                startedAt,
                now
            );
        }
        else
            session = WorkoutSession.StartFree(
                user,
                string.IsNullOrWhiteSpace(data.Name) ? "Entrenamiento libre" : data.Name,
                startedAt,
                now
            );
        workouts.Add(session);
        try
        {
            await unit.SaveAsync(ct);
        }
        catch (ConflictException ex)
        {
            throw new ConflictException(AlreadyActive, ex);
        }
        return await views.OfAsync(user, session, ct);
    }

    public Task<SessionView> DescribeAsync(CoreUserId user, Guid id, string name, string? notes, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.Describe(name, notes), ct);

    public async Task<SessionView> AddExerciseAsync(CoreUserId user, Guid id, Guid exerciseId, CancellationToken ct = default)
    {
        var exercise = await exercises.FindAsync(user, exerciseId, ct) ?? throw new NotFoundException("El ejercicio no existe.");
        return await ChangeAsync(user, id, s => s.AddExercise(exercise), ct);
    }

    public Task<SessionView> RemoveExerciseAsync(CoreUserId user, Guid id, Guid entry, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.RemoveExercise(entry), ct);

    public Task<SessionView> MoveExerciseAsync(CoreUserId user, Guid id, Guid entry, int position, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.MoveExercise(entry, position), ct);

    public Task<SessionView> AnnotateExerciseAsync(CoreUserId user, Guid id, Guid entry, string? notes, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.AnnotateExercise(entry, notes), ct);

    public Task<SessionView> GroupAsync(CoreUserId user, Guid id, IReadOnlyList<Guid> entries, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.GroupAsSuperset(entries), ct);

    public Task<SessionView> UngroupAsync(CoreUserId user, Guid id, Guid entry, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.Ungroup(entry), ct);

    public Task<SessionView> AddSetAsync(CoreUserId user, Guid id, Guid entry, SetRequest set, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.AddSet(entry, set.ToData()), ct);

    public Task<SessionView> ChangeSetAsync(
        CoreUserId user,
        Guid id,
        Guid entry,
        Guid setId,
        SetRequest set,
        CancellationToken ct = default
    ) => ChangeAsync(user, id, s => s.ChangeSet(entry, setId, set.ToData()), ct);

    public Task<SessionView> RemoveSetAsync(CoreUserId user, Guid id, Guid entry, Guid setId, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.RemoveSet(entry, setId), ct);

    /// <summary>Al completarse se recalculan los récords: la respuesta trae los conseguidos en ella.</summary>
    public Task<SessionView> CompleteAsync(CoreUserId user, Guid id, DateTime? finishedAt, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.Complete(finishedAt ?? clock.Now(), clock.Now()), ct);

    public Task<SessionView> CancelAsync(CoreUserId user, Guid id, CancellationToken ct = default) =>
        ChangeAsync(user, id, s => s.Cancel(clock.Now()), ct);

    public async Task<SessionView> ReopenAsync(CoreUserId user, Guid id, string reason, CancellationToken ct = default)
    {
        await EnsureNoneActiveAsync(user, ct);
        return await ChangeAsync(user, id, s => s.Reopen(reason), ct);
    }

    private const string AlreadyActive = "Ya tienes un entrenamiento en curso. Termínalo o cancélalo antes de abrir otro.";

    private async Task EnsureNoneActiveAsync(CoreUserId user, CancellationToken ct)
    {
        if (await workouts.FindActiveAsync(user, ct) is not null)
            throw new ConflictException(AlreadyActive);
    }

    private async Task<SessionView> ChangeAsync(CoreUserId user, Guid id, Action<WorkoutSession> change, CancellationToken ct)
    {
        var session = await workouts.GetAsync(user, id, ct);
        change(session);
        await unit.SaveAsync(ct);
        return await views.OfAsync(user, session, ct);
    }
}
