using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Workouts;
using Microsoft.Extensions.Logging;

namespace FitTrack.Application;

/// <summary>Recibe juntos los eventos de un guardado: importar cien carreras recalcula los récords una vez, no cien.</summary>
public interface IDomainEventHandler
{
    Task HandleAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct = default);
}

public class DomainEventDispatcher(IEnumerable<IDomainEventHandler> handlers) : IDomainEventDispatcher
{
    public async Task DispatchAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct = default)
    {
        foreach (var handler in handlers)
            await handler.HandleAsync(events, ct);
    }
}

/// <summary>Mantiene los récords al día. Se ejecuta en la transacción del cambio que los provoca.</summary>
public class UpdatePersonalRecords(IWorkoutRepository workouts, IRunRepository runs, IRecordRepository records) : IDomainEventHandler
{
    public async Task HandleAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct = default)
    {
        var exercises = events
            .SelectMany(e =>
                e switch
                {
                    WorkoutSessionCompleted c => c.ExerciseIds.Select(id => (c.OwnerId, Exercise: id)),
                    WorkoutSessionReopened r => r.ExerciseIds.Select(id => (r.OwnerId, Exercise: id)),
                    _ => [],
                }
            )
            .Distinct();
        foreach (var (owner, exercise) in exercises)
            Synchronize(
                owner,
                await records.OfExerciseAsync(owner, exercise, ct),
                PersonalRecordDetector.ForExercise(exercise, await workouts.CompletedWithAsync(owner, exercise, ct))
            );

        var runners = events
            .Select(e =>
                e switch
                {
                    RunningActivityLogged l => l.OwnerId,
                    RunningActivityImportedFromStrava i => i.OwnerId,
                    RunningActivityDeleted d => d.OwnerId,
                    _ => null,
                }
            )
            .OfType<CoreUserId>()
            .Distinct();
        foreach (var owner in runners)
            Synchronize(owner, await records.OfRunningAsync(owner, ct), PersonalRecordDetector.ForRunning(await runs.AllAsync(owner, ct)));
    }

    /// <summary>Solo toca lo que cambia: los récords que siguen siendo válidos no se anuncian otra vez.</summary>
    private void Synchronize(CoreUserId owner, IReadOnlyList<PersonalRecord> stored, IReadOnlyList<RecordMark> expected)
    {
        var current = stored.ToDictionary(r => r.Mark);
        foreach (var (_, obsolete) in current.ExceptBy(expected, r => r.Key))
            records.Remove(obsolete);
        foreach (var mark in expected.Where(m => !current.ContainsKey(m)))
            records.Add(new PersonalRecord(owner, mark));
    }
}

/// <summary>Deja rastro de lo ocurrido, sin datos personales ni de salud.</summary>
public class LogDomainEvents(ILogger<LogDomainEvents> log) : IDomainEventHandler
{
    public Task HandleAsync(IReadOnlyList<IDomainEvent> events, CancellationToken ct = default)
    {
        foreach (var e in events)
        {
            var id = e switch
            {
                WorkoutSessionCompleted x => x.SessionId,
                WorkoutSessionReopened x => x.SessionId,
                ExerciseCreated x => x.ExerciseId,
                PersonalRecordBroken x => x.RecordId,
                RunningActivityImportedFromStrava x => x.ActivityId,
                RunningActivityLogged x => x.ActivityId,
                RunningActivityDeleted x => x.ActivityId,
                _ => Guid.Empty,
            };
            log.LogInformation("Evento {Event} ({Id})", e.GetType().Name, id);
        }
        return Task.CompletedTask;
    }
}
