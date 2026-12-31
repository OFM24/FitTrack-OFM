using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Running;

namespace FitTrack.Application;

public sealed record SplitRequest(decimal Meters, int Seconds, int? AverageHeartRate = null);

public sealed record RunData(
    RunType Type,
    DateTime StartedAt,
    decimal Meters,
    int Seconds,
    string? Title = null,
    decimal? ElevationGain = null,
    int? AverageHeartRate = null,
    int? MaxHeartRate = null,
    string? Notes = null,
    IReadOnlyList<SplitRequest>? Splits = null
)
{
    internal RunMetrics Metrics =>
        new(StartedAt, new Distance(Meters), new Duration(Seconds), ElevationGain, AverageHeartRate, MaxHeartRate);
    internal IReadOnlyList<SplitData> SplitData =>
        [.. (Splits ?? []).Select(s => new SplitData(new Distance(s.Meters), new Duration(s.Seconds), s.AverageHeartRate))];
}

public class RunningLog(IRunRepository runs, IAthleteRepository athletes, IUnitOfWork unit, TimeProvider clock)
{
    public async Task<IReadOnlyList<RunView>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default)
    {
        var profile = await athletes.GetAsync(user, ct);
        return [.. (await runs.HistoryAsync(user, Math.Max(0, skip), Math.Clamp(take, 1, 100), ct)).Select(r => RunView.Of(r, profile))];
    }

    public async Task<RunView> GetAsync(CoreUserId user, Guid id, CancellationToken ct = default) =>
        RunView.Of(await FindAsync(user, id, ct), await athletes.GetAsync(user, ct));

    public async Task<RunView> LogAsync(CoreUserId user, RunData data, CancellationToken ct = default)
    {
        var profile = await athletes.GetAsync(user, ct);
        var run = RunningActivity.LogManual(user, data.Title, data.Type, data.Metrics, data.SplitData, data.Notes, clock.Now());
        runs.Add(run);
        await unit.SaveAsync(ct);
        return RunView.Of(run, profile);
    }

    /// <summary>De una importada solo cambia el título, el tipo y las notas.</summary>
    public async Task<RunView> EditAsync(CoreUserId user, Guid id, RunData data, CancellationToken ct = default)
    {
        var run = await FindAsync(user, id, ct);
        run.Describe(data.Title, data.Type, data.Notes);
        if (run.Source == RunSource.Manual)
            run.Correct(data.Metrics, data.SplitData, clock.Now());
        await unit.SaveAsync(ct);
        return RunView.Of(run, await athletes.GetAsync(user, ct));
    }

    public async Task DeleteAsync(CoreUserId user, Guid id, CancellationToken ct = default)
    {
        var run = await FindAsync(user, id, ct);
        if (run.Delete(clock.Now()))
            runs.Remove(run);
        await unit.SaveAsync(ct);
    }

    private async Task<RunningActivity> FindAsync(CoreUserId user, Guid id, CancellationToken ct) =>
        await runs.FindAsync(user, id, ct) ?? throw new NotFoundException("La carrera no existe.");
}
