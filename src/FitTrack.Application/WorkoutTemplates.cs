using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Templates;

namespace FitTrack.Application;

public sealed record TargetData(int Sets, int RestSeconds, int? RepMin = null, int? RepMax = null, int? HoldSeconds = null)
{
    internal ExerciseTarget ToTarget(LoadType load)
    {
        if (load == LoadType.Time && HoldSeconds is null) throw new DomainException("Los ejercicios por tiempo necesitan una duración objetivo.");
        if (load != LoadType.Time && (RepMin is null || RepMax is null)) throw new DomainException("Indica el rango de repeticiones de cada ejercicio.");
        return load == LoadType.Time ? new(Sets, null, new Duration(HoldSeconds!.Value), RestSeconds) : new(Sets, new RepRange(RepMin!.Value, RepMax!.Value), null, RestSeconds);
    }
}

public sealed record TemplateItemData(Guid ExerciseId, TargetData Target, int? Superset = null);

public sealed record TemplateData(string Name, IReadOnlyList<TemplateItemData> Exercises, string? Notes = null);

public class WorkoutTemplates(ITemplateRepository templates, IExerciseRepository exercises, IUnitOfWork unit)
{
    public async Task<IReadOnlyList<TemplateView>> ListAsync(CoreUserId user, CancellationToken ct = default)
    {
        var all = await templates.ListAsync(user, ct);
        var used = await exercises.GetAsync(user, [.. all.SelectMany(t => t.Exercises).Select(e => e.ExerciseId).Distinct()], ct);
        return [.. all.Select(t => View(t, used))];
    }

    public async Task<TemplateView> CreateAsync(CoreUserId user, TemplateData data, CancellationToken ct = default)
    {
        var (items, used) = await ItemsAsync(user, data, null, ct);
        var template = new WorkoutTemplate(user, data.Name, data.Notes, items);
        templates.Add(template);
        await unit.SaveAsync(ct);
        return View(template, used);
    }

    public async Task<TemplateView> UpdateAsync(CoreUserId user, Guid id, TemplateData data, CancellationToken ct = default)
    {
        var template = await FindAsync(user, id, ct);
        var (items, used) = await ItemsAsync(user, data, template, ct);
        template.Update(data.Name, data.Notes, items);
        await unit.SaveAsync(ct);
        return View(template, used);
    }

    /// <summary>Las sesiones que se empezaron con ella se conservan.</summary>
    public async Task DeleteAsync(CoreUserId user, Guid id, CancellationToken ct = default)
    {
        templates.Remove(await FindAsync(user, id, ct));
        await unit.SaveAsync(ct);
    }

    private async Task<WorkoutTemplate> FindAsync(CoreUserId user, Guid id, CancellationToken ct) => await templates.FindAsync(user, id, ct) ?? throw new NotFoundException("La rutina no existe.");

    private async Task<(IReadOnlyList<TemplateItem>, IReadOnlyDictionary<Guid, Exercise>)> ItemsAsync(CoreUserId user, TemplateData data, WorkoutTemplate? current, CancellationToken ct)
    {
        var used = await exercises.GetAsync(user, [.. data.Exercises.Select(e => e.ExerciseId).Distinct()], ct);
        // Un ejercicio archivado que ya estaba en la rutina no impide cambiar el resto.
        var kept = current?.Exercises.Select(e => e.ExerciseId).ToHashSet() ?? [];
        var items = data.Exercises.Select(item =>
        {
            var exercise = used.GetValueOrDefault(item.ExerciseId) ?? throw new NotFoundException("Uno de los ejercicios no existe.");
            if (!kept.Contains(exercise.Id)) exercise.EnsureUsableBy(user);
            return new TemplateItem(exercise.Id, item.Target.ToTarget(exercise.LoadType), item.Superset);
        }).ToList();
        return (items, used);
    }

    private static TemplateView View(WorkoutTemplate t, IReadOnlyDictionary<Guid, Exercise> used) => new(t.Id, t.Name, t.Notes,
        [.. t.Exercises.Select(e => (Item: e, Exercise: used[e.ExerciseId])).Select(x => new TemplateExerciseView(x.Exercise.Id, x.Exercise.Name, x.Exercise.LoadType, x.Exercise.ArchivedAt is not null, TargetView.Of(x.Item.Target)!, x.Item.Superset))]);
}
