using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Templates;

namespace FitTrack.Domain.Workouts;

/// <summary>Calentamiento y aproximación preparan; las demás son series efectivas. El volumen solo deja fuera el calentamiento.</summary>
public enum SetType
{
    Warmup,
    Approach,
    Working,
    DropSet,
    Failure,
}

/// <summary>Datos de una serie, todavía sin comprobar contra el tipo de ejercicio.</summary>
public sealed record SetData(SetType Type, Weight? Weight, Repetitions? Reps, Duration? Duration, Rpe? Effort, string? Notes = null);

/// <summary>Un ejercicio dentro de una sesión. Solo cambia a través de <see cref="WorkoutSession"/>.</summary>
public class ExerciseEntry
{
    public const int MaxSets = 50;
    private readonly List<SetEntry> _sets = [];

    private ExerciseEntry() { }

    internal ExerciseEntry(Exercise exercise, int position, ExerciseTarget? target, int? superset) =>
        (ExerciseId, LoadType, Position, Target, Superset) = (exercise.Id, exercise.LoadType, position, target, superset);

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ExerciseId { get; private set; }

    /// <summary>Copiado del ejercicio, para poder validar las series sin salir del agregado.</summary>
    public LoadType LoadType { get; private set; }
    public int Position { get; private set; }
    public int? Superset { get; private set; }
    public ExerciseTarget? Target { get; private set; }
    public string? Notes { get; private set; }
    public IReadOnlyList<SetEntry> Sets => [.. _sets.OrderBy(s => s.Position)];

    internal void MoveTo(int position) => Position = position;

    internal void JoinSuperset(int? group) => Superset = group;

    internal void Annotate(string? notes) => Notes = Text.Optional(notes, 500, "Las notas");

    internal SetEntry AddSet(SetData data)
    {
        if (_sets.Count >= MaxSets)
            throw new DomainException($"Un ejercicio admite hasta {MaxSets} series por sesión.");
        var set = new SetEntry(_sets.Count + 1, Validated(data));
        _sets.Add(set);
        return set;
    }

    internal void ChangeSet(Guid setId, SetData data) => Set(setId).Change(Validated(data));

    internal void RemoveSet(Guid setId)
    {
        _sets.Remove(Set(setId));
        var order = Sets;
        for (var i = 0; i < order.Count; i++)
            order[i].MoveTo(i + 1);
    }

    private SetEntry Set(Guid id) => _sets.SingleOrDefault(s => s.Id == id) ?? throw new NotFoundException("La serie no existe.");

    private SetData Validated(SetData data)
    {
        if (!Enum.IsDefined(data.Type))
            throw new DomainException("El tipo de serie no es válido.");
        if (LoadType == LoadType.Time)
        {
            if (data.Duration is null)
                throw new DomainException("Este ejercicio se mide por tiempo: indica la duración.");
            if (data.Reps is not null)
                throw new DomainException("Este ejercicio se mide por tiempo: no lleva repeticiones.");
            return data;
        }
        if (data.Reps is null)
            throw new DomainException("Indica las repeticiones.");
        if (data.Duration is not null)
            throw new DomainException("La duración solo se anota en los ejercicios por tiempo.");
        if (LoadType == LoadType.Bodyweight)
            return data; // Sin peso o a cero es solo el cuerpo; con peso, lastre.
        return data.Weight is { Value: > 0 }
            ? data
            : throw new DomainException("Indica el peso. Solo puede ser cero en los ejercicios con el peso del cuerpo.");
    }
}

public class SetEntry
{
    private SetEntry() { }

    internal SetEntry(int position, SetData data)
    {
        Position = position;
        Change(data);
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public int Position { get; private set; }
    public SetType Type { get; private set; }

    /// <summary>En los ejercicios con el peso del cuerpo, solo el lastre.</summary>
    public Weight? Weight { get; private set; }
    public Repetitions? Reps { get; private set; }
    public Duration? Duration { get; private set; }
    public Rpe? Effort { get; private set; }
    public string? Notes { get; private set; }

    /// <summary>Cuenta para los récords y la progresión.</summary>
    public bool IsEffective => Type is not (SetType.Warmup or SetType.Approach);

    internal void MoveTo(int position) => Position = position;

    internal void Change(SetData data) =>
        (Type, Weight, Reps, Duration, Effort, Notes) = (
            data.Type,
            data.Weight,
            data.Reps,
            data.Duration,
            data.Effort,
            Text.Optional(data.Notes, 300, "La nota")
        );
}
