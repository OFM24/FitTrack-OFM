using FitTrack.Domain.Common;

namespace FitTrack.Domain.Exercises;

public enum MuscleGroup
{
    Chest,
    Back,
    Shoulders,
    Biceps,
    Triceps,
    Forearms,
    Quadriceps,
    Hamstrings,
    Glutes,
    Calves,
    Adductors,
    Core,
    Traps,
    LowerBack,
}

public enum Equipment
{
    Barbell,
    EzBar,
    TrapBar,
    Dumbbell,
    Kettlebell,
    Machine,
    Cable,
    Bodyweight,
    Other,
}

public enum MovementPattern
{
    HorizontalPush,
    VerticalPush,
    HorizontalPull,
    VerticalPull,
    Squat,
    Hinge,
    Lunge,
    Core,
    Isolation,
    Carry,
}

/// <summary>Cómo se mide una serie: con peso y repeticiones, con el cuerpo (y lastre opcional) o por tiempo.</summary>
public enum LoadType
{
    Barbell,
    Dumbbell,
    Machine,
    Bodyweight,
    Time,
}

public sealed record ExerciseDetails(
    string Name,
    MuscleGroup PrimaryMuscle,
    IReadOnlyCollection<MuscleGroup> SecondaryMuscles,
    Equipment Equipment,
    MovementPattern Pattern,
    LoadType LoadType
);

public sealed record ExerciseCreated(Guid ExerciseId, CoreUserId OwnerId, string Name) : IDomainEvent;

/// <summary>Ejercicio del catálogo global (sin dueño, solo lectura) o propio de un usuario.</summary>
public class Exercise : AggregateRoot
{
    public const int NameMax = 100;
    private List<MuscleGroup> _secondaryMuscles = [];

    private Exercise() { }

    public static Exercise CreateCustom(CoreUserId owner, ExerciseDetails details)
    {
        var exercise = new Exercise { OwnerId = owner };
        exercise.Apply(details);
        exercise.Raise(new ExerciseCreated(exercise.Id, owner, exercise.Name));
        return exercise;
    }

    /// <summary>Nulo en los globales.</summary>
    public CoreUserId? OwnerId { get; private set; }
    public string Name { get; private set; } = null!;
    public MuscleGroup PrimaryMuscle { get; private set; }
    public IReadOnlyList<MuscleGroup> SecondaryMuscles => _secondaryMuscles;
    public Equipment Equipment { get; private set; }
    public MovementPattern Pattern { get; private set; }
    public LoadType LoadType { get; private set; }

    /// <summary>Baja lógica: deja de ofrecerse, pero el historial lo sigue mostrando.</summary>
    public DateTime? ArchivedAt { get; private set; }
    public bool IsGlobal => OwnerId is null;

    public bool IsVisibleTo(CoreUserId user) => IsGlobal || OwnerId == user;

    /// <param name="hasHistory">Hay series anotadas: cambiar cómo se miden las dejaría sin sentido.</param>
    /// <param name="inTemplates">Está en alguna rutina, con un objetivo de repeticiones o de duración.</param>
    public void Edit(CoreUserId user, ExerciseDetails details, bool hasHistory, bool inTemplates)
    {
        EnsureOwnedBy(user);
        if (inTemplates && (details.LoadType == LoadType.Time) != (LoadType == LoadType.Time))
            throw new DomainException(
                "Está en una rutina, con un objetivo que dejaría de tener sentido. Quítalo antes de ella para medirlo de otra forma."
            );
        if (hasHistory && details.LoadType != LoadType)
            throw new DomainException("El tipo de carga no se puede cambiar: ya hay series anotadas con este ejercicio. Crea otro.");
        Apply(details);
    }

    public void Archive(CoreUserId user, DateTime nowUtc)
    {
        EnsureOwnedBy(user);
        ArchivedAt ??= nowUtc;
    }

    public void Restore(CoreUserId user)
    {
        EnsureOwnedBy(user);
        ArchivedAt = null;
    }

    /// <summary>Comprueba que el usuario puede añadirlo a una sesión o a una plantilla.</summary>
    public void EnsureUsableBy(CoreUserId user)
    {
        if (!IsVisibleTo(user))
            throw new NotFoundException("El ejercicio no existe.");
        if (ArchivedAt is not null)
            throw new DomainException($"«{Name}» está archivado. Recupéralo para volver a usarlo.");
    }

    private void EnsureOwnedBy(CoreUserId user)
    {
        if (IsGlobal)
            throw new ForbiddenException("Los ejercicios del catálogo no se pueden modificar.");
        if (OwnerId != user)
            throw new NotFoundException("El ejercicio no existe.");
    }

    private void Apply(ExerciseDetails d)
    {
        if (
            !Enum.IsDefined(d.PrimaryMuscle)
            || d.SecondaryMuscles.Any(m => !Enum.IsDefined(m))
            || !Enum.IsDefined(d.Equipment)
            || !Enum.IsDefined(d.Pattern)
            || !Enum.IsDefined(d.LoadType)
        )
            throw new DomainException("La clasificación del ejercicio no es válida.");
        if (d.SecondaryMuscles.Contains(d.PrimaryMuscle))
            throw new DomainException("El músculo principal no puede ser también secundario.");
        Name = Text.Required(d.Name, NameMax, "El nombre");
        (PrimaryMuscle, Equipment, Pattern, LoadType) = (d.PrimaryMuscle, d.Equipment, d.Pattern, d.LoadType);
        _secondaryMuscles = [.. d.SecondaryMuscles.Distinct()];
    }
}
