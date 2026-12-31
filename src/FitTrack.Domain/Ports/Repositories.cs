using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;

namespace FitTrack.Domain.Ports;

/// <summary>Un perfil por usuario de CORE. En todos los repositorios se busca por usuario: lo de otro no existe.</summary>
public interface IAthleteRepository
{
    Task<AthleteProfile?> FindAsync(CoreUserId user, CancellationToken ct = default);
    void Add(AthleteProfile profile);
}

public interface IExerciseRepository
{
    /// <summary>Los globales y los suyos.</summary>
    Task<IReadOnlyList<Exercise>> ListAsync(CoreUserId user, bool includeArchived, CancellationToken ct = default);
    Task<Exercise?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default);

    /// <summary>Por identificador, incluidos los archivados. Omite los que el usuario no puede ver.</summary>
    Task<IReadOnlyDictionary<Guid, Exercise>> GetAsync(CoreUserId user, IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<bool> HasHistoryAsync(Guid id, CancellationToken ct = default);
    Task<bool> IsInTemplatesAsync(Guid id, CancellationToken ct = default);
    void Add(Exercise exercise);
}

public interface ITemplateRepository
{
    Task<IReadOnlyList<WorkoutTemplate>> ListAsync(CoreUserId user, CancellationToken ct = default);
    Task<WorkoutTemplate?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default);
    void Add(WorkoutTemplate template);
    void Remove(WorkoutTemplate template);
}

public interface IWorkoutRepository
{
    Task<WorkoutSession?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default);
    Task<WorkoutSession?> FindActiveAsync(CoreUserId user, CancellationToken ct = default);

    /// <summary>Terminadas y canceladas, de la más reciente a la más antigua.</summary>
    Task<IReadOnlyList<WorkoutSession>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default);
    Task<IReadOnlyList<WorkoutSession>> CompletedAsync(CoreUserId user, DateRange range, CancellationToken ct = default);

    /// <summary>Completadas que incluyen el ejercicio, de la más antigua a la más reciente.</summary>
    Task<IReadOnlyList<WorkoutSession>> CompletedWithAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default);

    /// <summary>
    /// Cada ejercicio como quedó en la última sesión completada en la que se hizo. Omite los que no se han hecho nunca.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ExerciseEntry>> LastEntriesAsync(
        CoreUserId user,
        IReadOnlyCollection<Guid> exerciseIds,
        CancellationToken ct = default
    );
    void Add(WorkoutSession session);
}

public interface IRunRepository
{
    Task<RunningActivity?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<RunningActivity>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default);

    /// <summary>Para deducir los récords: todas menos las borradas.</summary>
    Task<IReadOnlyList<RunningActivity>> AllAsync(CoreUserId user, CancellationToken ct = default);
    Task<IReadOnlyList<RunningActivity>> InAsync(CoreUserId user, DateRange range, CancellationToken ct = default);

    /// <summary>Incluye las borradas aquí, para no importarlas de nuevo.</summary>
    Task<IReadOnlyDictionary<string, RunningActivity>> ByExternalIdAsync(
        CoreUserId user,
        IReadOnlyCollection<string> externalIds,
        CancellationToken ct = default
    );

    /// <summary>Importadas de las que aún no se han pedido los parciales, las más recientes primero.</summary>
    Task<IReadOnlyList<RunningActivity>> WithoutSplitsAsync(CoreUserId user, int take, CancellationToken ct = default);

    /// <summary>Todas las que han venido de Strava, incluidas las borradas aquí.</summary>
    Task<IReadOnlyList<RunningActivity>> ImportedAsync(CoreUserId user, CancellationToken ct = default);
    void Add(RunningActivity run);
    void Remove(RunningActivity run);
}

public interface IRecordRepository
{
    Task<IReadOnlyList<PersonalRecord>> ListAsync(CoreUserId user, CancellationToken ct = default);
    Task<IReadOnlyList<PersonalRecord>> OfExerciseAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default);
    Task<IReadOnlyList<PersonalRecord>> OfRunningAsync(CoreUserId user, CancellationToken ct = default);
    Task<IReadOnlyList<PersonalRecord>> OfSourceAsync(CoreUserId user, Guid sourceId, CancellationToken ct = default);
    void Add(PersonalRecord record);
    void Remove(PersonalRecord record);
}

public interface IStravaConnectionRepository
{
    Task<StravaConnection?> FindAsync(CoreUserId user, CancellationToken ct = default);
    void Add(StravaConnection connection);
    void Remove(StravaConnection connection);
}

/// <summary>Atiende los eventos ocurridos en un mismo guardado.</summary>
public interface IDomainEventDispatcher
{
    Task DispatchAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct = default);
}

public interface IAccessSessionRepository
{
    Task<AccessSession?> FindAsync(string hash, CancellationToken ct = default);
    Task AddAsync(AccessSession session, CancellationToken ct = default);
    Task RemoveAsync(string hash, CancellationToken ct = default);

    /// <summary>Cierra las que se abrieron desde esa sesión del SSO o, si no se indica, todas las del usuario.</summary>
    Task RemoveFromSsoAsync(string? ssoSession, CoreUserId? user, CancellationToken ct = default);
    Task RemoveExpiredAsync(DateTime nowUtc, CancellationToken ct = default);
}

public interface IUnitOfWork
{
    /// <summary>Guarda y atiende los eventos de dominio pendientes en una sola transacción: o se aplica todo, o nada.</summary>
    /// <exception cref="ConflictException">Otro cambio simultáneo ha llegado antes.</exception>
    Task SaveAsync(CancellationToken ct = default);
}
