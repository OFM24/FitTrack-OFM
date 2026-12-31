using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;

namespace FitTrack.Domain.Templates;

/// <summary>Repeticiones objetivo, por ejemplo de 8 a 12.</summary>
public sealed record RepRange
{
    public RepRange(int min, int max)
    {
        if (min < 1 || max < min || max > 100)
            throw new DomainException("El rango de repeticiones debe ir de menor a mayor, entre 1 y 100.");
        (Min, Max) = (min, max);
    }

    public int Min { get; }
    public int Max { get; }
}

/// <summary>Lo que se pretende hacer de un ejercicio: por repeticiones o, si se mide por tiempo, por duración.</summary>
public sealed record ExerciseTarget
{
    private ExerciseTarget() { } // EF Core

    public ExerciseTarget(int sets, RepRange? reps, Duration? hold, int restSeconds)
    {
        if (sets is < 1 or > 20)
            throw new DomainException("Las series objetivo van de 1 a 20.");
        if (reps is null == hold is null)
            throw new DomainException("Indica un rango de repeticiones o una duración objetivo.");
        if (restSeconds is < 0 or > 1800)
            throw new DomainException("El descanso va de 0 a 30 minutos.");
        (Sets, RepMin, RepMax, HoldSeconds, RestSeconds) = (sets, reps?.Min, reps?.Max, hold?.Seconds, restSeconds);
    }

    /// <summary>El que corresponde a cómo se mide el ejercicio. Los datos de la otra medida se ignoran.</summary>
    public static ExerciseTarget For(LoadType load, int sets, int? repMin, int? repMax, int? holdSeconds, int restSeconds)
    {
        if (load == LoadType.Time)
        {
            if (holdSeconds is not { } seconds)
                throw new DomainException("Los ejercicios por tiempo necesitan una duración objetivo.");
            return new(sets, null, new Duration(seconds), restSeconds);
        }
        if (repMin is not { } min || repMax is not { } max)
            throw new DomainException("Indica el rango de repeticiones de cada ejercicio.");
        return new(sets, new RepRange(min, max), null, restSeconds);
    }

    public int Sets { get; private init; }
    public int? RepMin { get; private init; }
    public int? RepMax { get; private init; }
    public int? HoldSeconds { get; private init; }
    public int RestSeconds { get; private init; }
    public RepRange? Reps => RepMin is { } min && RepMax is { } max ? new(min, max) : null;

    /// <summary>Tiene sentido para un ejercicio que se mide así.</summary>
    public bool Suits(LoadType load) => load == LoadType.Time == HoldSeconds is not null;
}

/// <param name="Superset">Los ejercicios con el mismo número se hacen seguidos, sin descanso entre ellos.</param>
public sealed record TemplateItem(Guid ExerciseId, ExerciseTarget Target, int? Superset = null);

public class TemplateExercise
{
    private TemplateExercise() { }

    internal TemplateExercise(int position, TemplateItem item) =>
        (Position, ExerciseId, Target, Superset) = (position, item.ExerciseId, item.Target, item.Superset);

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public int Position { get; private set; }
    public Guid ExerciseId { get; private set; }
    public ExerciseTarget Target { get; private set; } = null!;
    public int? Superset { get; private set; }
}

/// <summary>Rutina reutilizable. Al empezar una sesión se copia: cambiarla después no altera lo ya entrenado.</summary>
public class WorkoutTemplate : AggregateRoot
{
    public const int NameMax = 100,
        MaxExercises = 30;
    private readonly List<TemplateExercise> _exercises = [];

    private WorkoutTemplate() { }

    public WorkoutTemplate(CoreUserId owner, string name, string? notes, IReadOnlyList<TemplateItem> items)
    {
        OwnerId = owner;
        Update(name, notes, items);
    }

    public CoreUserId OwnerId { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string? Notes { get; private set; }
    public IReadOnlyList<TemplateExercise> Exercises => [.. _exercises.OrderBy(e => e.Position)];

    public void Update(string name, string? notes, IReadOnlyList<TemplateItem> items)
    {
        if (items.Count is 0 or > MaxExercises)
            throw new DomainException($"Una rutina tiene entre 1 y {MaxExercises} ejercicios.");
        if (items.Where(i => i.Superset is not null).GroupBy(i => i.Superset).Any(g => g.Count() < 2))
            throw new DomainException("Una superserie necesita al menos dos ejercicios.");
        Name = Text.Required(name, NameMax, "El nombre");
        Notes = Text.Optional(notes, 1000, "Las notas");
        _exercises.Clear();
        _exercises.AddRange(items.Select((item, i) => new TemplateExercise(i + 1, item)));
    }
}
