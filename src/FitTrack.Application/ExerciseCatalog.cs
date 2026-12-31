using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;

namespace FitTrack.Application;

public class ExerciseCatalog(IExerciseRepository exercises, IUnitOfWork unit, TimeProvider clock)
{
    public async Task<IReadOnlyList<ExerciseView>> ListAsync(CoreUserId user, bool includeArchived, CancellationToken ct = default) =>
        [.. (await exercises.ListAsync(user, includeArchived, ct)).Select(ExerciseView.Of)];

    public async Task<ExerciseView> CreateAsync(CoreUserId user, ExerciseDetails details, CancellationToken ct = default)
    {
        var exercise = Exercise.CreateCustom(user, details);
        exercises.Add(exercise);
        await SaveAsync(ct);
        return ExerciseView.Of(exercise);
    }

    public async Task<ExerciseView> EditAsync(CoreUserId user, Guid id, ExerciseDetails details, CancellationToken ct = default)
    {
        var exercise = await FindAsync(user, id, ct);
        exercise.Edit(user, details, await exercises.HasHistoryAsync(id, ct), await exercises.IsInTemplatesAsync(id, ct));
        await SaveAsync(ct);
        return ExerciseView.Of(exercise);
    }

    /// <summary>Nunca se borra: su historial y sus récords siguen necesitándolo.</summary>
    public async Task ArchiveAsync(CoreUserId user, Guid id, CancellationToken ct = default)
    {
        (await FindAsync(user, id, ct)).Archive(user, clock.Now());
        await unit.SaveAsync(ct);
    }

    public async Task RestoreAsync(CoreUserId user, Guid id, CancellationToken ct = default)
    {
        (await FindAsync(user, id, ct)).Restore(user);
        await unit.SaveAsync(ct);
    }

    private async Task<Exercise> FindAsync(CoreUserId user, Guid id, CancellationToken ct) =>
        await exercises.FindAsync(user, id, ct) ?? throw new NotFoundException("El ejercicio no existe.");

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await unit.SaveAsync(ct);
        }
        catch (ConflictException ex)
        {
            throw new ConflictException("Ya tienes un ejercicio con ese nombre, quizá archivado.", ex);
        }
    }
}
