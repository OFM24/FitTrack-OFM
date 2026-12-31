using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Templates;

namespace FitTrack.Domain.Workouts;

public enum WorkoutStatus
{
    InProgress,
    Completed,
    Cancelled,
}

public sealed record WorkoutSessionCompleted(Guid SessionId, CoreUserId OwnerId, IReadOnlyList<Guid> ExerciseIds) : IDomainEvent;

/// <summary>Una sesión completada vuelve a estar abierta: lo que se dedujo de ella deja de valer hasta que se cierre otra vez.</summary>
public sealed record WorkoutSessionReopened(Guid SessionId, CoreUserId OwnerId, IReadOnlyList<Guid> ExerciseIds, string Reason)
    : IDomainEvent;

/// <summary>
/// Entrenamiento de gimnasio. Solo se puede cambiar mientras está <see cref="WorkoutStatus.InProgress"/>:
/// se completa, se cancela o, una vez completado, se reabre indicando el motivo.
/// </summary>
public class WorkoutSession : AggregateRoot
{
    public const int NameMax = 100,
        NotesMax = 2000,
        MaxEntries = 30;

    /// <summary>Margen para relojes de cliente y servidor que no coinciden.</summary>
    private static readonly TimeSpan ClockSkew = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxLength = TimeSpan.FromHours(24);
    private readonly List<ExerciseEntry> _entries = [];

    private WorkoutSession() { }

    private WorkoutSession(CoreUserId owner, string name, DateTime startedAt, DateTime nowUtc)
    {
        if (startedAt > nowUtc + ClockSkew)
            throw new DomainException("Un entrenamiento no puede empezar en el futuro.");
        (OwnerId, Name, StartedAt) = (owner, Text.Required(name, NameMax, "El nombre"), startedAt.ToSecond());
    }

    public static WorkoutSession StartFree(CoreUserId owner, string name, DateTime startedAt, DateTime nowUtc) =>
        new(owner, name, startedAt, nowUtc);

    /// <summary>
    /// Copia la rutina. Un objetivo que no corresponde a cómo se mide el ejercicio no se copia: queda alguno de cuando se podía
    /// cambiar la medida de un ejercicio que ya estaba en una rutina.
    /// </summary>
    /// <param name="exercises">Los de la plantilla. Los archivados desde que se creó se omiten.</param>
    public static WorkoutSession StartFrom(
        WorkoutTemplate template,
        CoreUserId owner,
        IReadOnlyDictionary<Guid, Exercise> exercises,
        DateTime startedAt,
        DateTime nowUtc
    )
    {
        if (template.OwnerId != owner)
            throw new NotFoundException("La rutina no existe.");
        var session = new WorkoutSession(owner, template.Name, startedAt, nowUtc) { TemplateId = template.Id };
        foreach (var item in template.Exercises)
        {
            if (exercises.TryGetValue(item.ExerciseId, out var exercise) && exercise.IsVisibleTo(owner) && exercise.ArchivedAt is null)
            {
                var target = item.Target.Suits(exercise.LoadType) ? item.Target : null;
                session._entries.Add(new ExerciseEntry(exercise, session._entries.Count + 1, target, item.Superset));
            }
        }
        session.DissolveBrokenSupersets();
        return session;
    }

    public CoreUserId OwnerId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public Guid? TemplateId { get; private set; }
    public DateTime StartedAt { get; private set; }
    public DateTime? FinishedAt { get; private set; }
    public WorkoutStatus Status { get; private set; }
    public string? Notes { get; private set; }
    public string? ReopenReason { get; private set; }

    /// <summary>Detecta dos cambios a la vez, por ejemplo desde el móvil y el ordenador.</summary>
    public int Version { get; private set; }
    public IReadOnlyList<ExerciseEntry> Entries => [.. _entries.OrderBy(e => e.Position)];
    public TimeSpan? Length => FinishedAt - StartedAt;

    public void Describe(string name, string? notes)
    {
        Change();
        Name = Text.Required(name, NameMax, "El nombre");
        Notes = Text.Optional(notes, NotesMax, "Las notas");
    }

    public ExerciseEntry AddExercise(Exercise exercise)
    {
        Change();
        exercise.EnsureUsableBy(OwnerId);
        if (_entries.Count >= MaxEntries)
            throw new DomainException($"Una sesión admite hasta {MaxEntries} ejercicios.");
        var entry = new ExerciseEntry(exercise, _entries.Count + 1, null, null);
        _entries.Add(entry);
        return entry;
    }

    public void RemoveExercise(Guid entryId)
    {
        Change();
        _entries.Remove(Entry(entryId));
        Renumber(Entries);
        DissolveBrokenSupersets();
    }

    public void MoveExercise(Guid entryId, int position)
    {
        Change();
        var entry = Entry(entryId);
        List<ExerciseEntry> order = [.. Entries.Where(e => e != entry)];
        order.Insert(Math.Clamp(position, 1, _entries.Count) - 1, entry);
        Renumber(order);
    }

    public void AnnotateExercise(Guid entryId, string? notes)
    {
        Change();
        Entry(entryId).Annotate(notes);
    }

    /// <summary>Agrupa ejercicios que se hacen seguidos. Si alguno ya estaba en otra superserie, la deja.</summary>
    public void GroupAsSuperset(IReadOnlyCollection<Guid> entryIds)
    {
        Change();
        ExerciseEntry[] entries = [.. entryIds.Distinct().Select(Entry)];
        if (entries.Length < 2)
            throw new DomainException("Una superserie necesita al menos dos ejercicios.");
        var group = _entries.Max(e => e.Superset ?? 0) + 1;
        foreach (var entry in entries)
            entry.JoinSuperset(group);
        DissolveBrokenSupersets();
    }

    public void Ungroup(Guid entryId)
    {
        Change();
        Entry(entryId).JoinSuperset(null);
        DissolveBrokenSupersets();
    }

    public SetEntry AddSet(Guid entryId, SetData data)
    {
        Change();
        return Entry(entryId).AddSet(data);
    }

    public void ChangeSet(Guid entryId, Guid setId, SetData data)
    {
        Change();
        Entry(entryId).ChangeSet(setId, data);
    }

    public void RemoveSet(Guid entryId, Guid setId)
    {
        Change();
        Entry(entryId).RemoveSet(setId);
    }

    public void Complete(DateTime finishedAt, DateTime nowUtc)
    {
        Change();
        finishedAt = finishedAt.ToSecond();
        if (finishedAt < StartedAt)
            throw new DomainException("La sesión no puede terminar antes de empezar.");
        if (finishedAt > nowUtc + ClockSkew)
            throw new DomainException("La sesión no puede terminar en el futuro.");
        if (finishedAt - StartedAt > MaxLength)
            throw new DomainException("Una sesión no puede durar más de 24 horas. Corrige la hora de fin.");
        if (_entries.All(e => e.Sets.Count == 0))
            throw new DomainException("Anota al menos una serie antes de terminar, o cancela la sesión.");
        (Status, FinishedAt) = (WorkoutStatus.Completed, finishedAt);
        Raise(new WorkoutSessionCompleted(Id, OwnerId, ExerciseIds()));
    }

    public void Cancel(DateTime nowUtc)
    {
        Change();
        (Status, FinishedAt) = (WorkoutStatus.Cancelled, nowUtc < StartedAt ? StartedAt : nowUtc.ToSecond());
    }

    /// <summary>Única forma de corregir una sesión completada. Las canceladas no se reabren.</summary>
    public void Reopen(string reason)
    {
        if (Status != WorkoutStatus.Completed)
            throw new DomainException("Solo se puede reabrir una sesión completada.");
        ReopenReason = Text.Required(reason, 300, "El motivo");
        (Status, FinishedAt) = (WorkoutStatus.InProgress, null);
        Version++;
        Raise(new WorkoutSessionReopened(Id, OwnerId, ExerciseIds(), ReopenReason));
    }

    private void Change()
    {
        if (Status == WorkoutStatus.Completed)
            throw new DomainException("La sesión está terminada. Reábrela para corregirla.");
        if (Status == WorkoutStatus.Cancelled)
            throw new DomainException("La sesión está cancelada y no se puede modificar.");
        Version++;
    }

    private Guid[] ExerciseIds() => [.. _entries.Select(e => e.ExerciseId).Distinct()];

    private ExerciseEntry Entry(Guid id) =>
        _entries.SingleOrDefault(e => e.Id == id) ?? throw new NotFoundException("El ejercicio no está en la sesión.");

    private static void Renumber(IReadOnlyList<ExerciseEntry> order)
    {
        for (var i = 0; i < order.Count; i++)
            order[i].MoveTo(i + 1);
    }

    private void DissolveBrokenSupersets()
    {
        foreach (
            var alone in _entries
                .Where(e => e.Superset is not null)
                .GroupBy(e => e.Superset)
                .Where(g => g.Count() < 2)
                .SelectMany(g => g)
                .ToList()
        )
            alone.JoinSuperset(null);
    }
}
