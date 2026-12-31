using Artifact.FitTrack.MySql.Context;
using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;
using Microsoft.EntityFrameworkCore;

namespace Artifact.FitTrack.MySql.Repositories;

public class AthleteRepository(FitTrackDbContext db) : IAthleteRepository
{
    public Task<AthleteProfile?> FindAsync(CoreUserId user, CancellationToken ct = default) => db.Athletes.SingleOrDefaultAsync(a => a.UserId == user, ct);
    public void Add(AthleteProfile profile) => db.Athletes.Add(profile);
}

public class ExerciseRepository(FitTrackDbContext db) : IExerciseRepository
{
    public async Task<IReadOnlyList<Exercise>> ListAsync(CoreUserId user, bool includeArchived, CancellationToken ct = default) =>
        await Visible(user).Where(e => includeArchived || e.ArchivedAt == null).OrderBy(e => e.Name).ToListAsync(ct);

    public Task<Exercise?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default) => Visible(user).SingleOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyDictionary<Guid, Exercise>> GetAsync(CoreUserId user, IReadOnlyCollection<Guid> ids, CancellationToken ct = default) =>
        ids.Count == 0 ? new Dictionary<Guid, Exercise>() : await Visible(user).Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);

    public Task<bool> HasHistoryAsync(Guid id, CancellationToken ct = default) => db.Set<ExerciseEntry>().AnyAsync(e => e.ExerciseId == id, ct);
    public Task<bool> IsInTemplatesAsync(Guid id, CancellationToken ct = default) => db.Set<TemplateExercise>().AnyAsync(e => e.ExerciseId == id, ct);
    public void Add(Exercise exercise) => db.Exercises.Add(exercise);

    private IQueryable<Exercise> Visible(CoreUserId user) => db.Exercises.Where(e => e.OwnerId == null || e.OwnerId == user);
}

public class TemplateRepository(FitTrackDbContext db) : ITemplateRepository
{
    public async Task<IReadOnlyList<WorkoutTemplate>> ListAsync(CoreUserId user, CancellationToken ct = default) => await db.Templates.Where(t => t.OwnerId == user).OrderBy(t => t.Name).ToListAsync(ct);
    public Task<WorkoutTemplate?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default) => db.Templates.SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == user, ct);
    public void Add(WorkoutTemplate template) => db.Templates.Add(template);
    public void Remove(WorkoutTemplate template) => db.Templates.Remove(template);
}

public class WorkoutRepository(FitTrackDbContext db) : IWorkoutRepository
{
    public Task<WorkoutSession?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default) => Of(user).SingleOrDefaultAsync(s => s.Id == id, ct);
    public Task<WorkoutSession?> FindActiveAsync(CoreUserId user, CancellationToken ct = default) => Of(user).SingleOrDefaultAsync(s => s.Status == WorkoutStatus.InProgress, ct);

    public async Task<IReadOnlyList<WorkoutSession>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default) =>
        await Of(user).Where(s => s.Status != WorkoutStatus.InProgress).OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.Id).Skip(skip).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<WorkoutSession>> CompletedAsync(CoreUserId user, DateRange range, CancellationToken ct = default)
    {
        var (from, to) = (range.From, range.To);
        return await Completed(user).Where(s => s.StartedAt >= from && s.StartedAt < to).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<WorkoutSession>> CompletedWithAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default) =>
        await With(user, exerciseId).OrderBy(s => s.StartedAt).ThenBy(s => s.Id).ToListAsync(ct);

    public Task<WorkoutSession?> LastWithAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default) =>
        With(user, exerciseId).OrderByDescending(s => s.StartedAt).ThenByDescending(s => s.Id).FirstOrDefaultAsync(ct);

    public void Add(WorkoutSession session) => db.Workouts.Add(session);

    private IQueryable<WorkoutSession> Of(CoreUserId user) => db.Workouts.Where(s => s.OwnerId == user);
    private IQueryable<WorkoutSession> Completed(CoreUserId user) => Of(user).Where(s => s.Status == WorkoutStatus.Completed);
    private IQueryable<WorkoutSession> With(CoreUserId user, Guid exerciseId) => Completed(user).Where(s => s.Entries.Any(e => e.ExerciseId == exerciseId && e.Sets.Any()));
}

public class RunRepository(FitTrackDbContext db) : IRunRepository
{
    public Task<RunningActivity?> FindAsync(CoreUserId user, Guid id, CancellationToken ct = default) => Of(user).SingleOrDefaultAsync(r => r.Id == id, ct);

    public async Task<IReadOnlyList<RunningActivity>> HistoryAsync(CoreUserId user, int skip, int take, CancellationToken ct = default) =>
        await Of(user).OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id).Skip(skip).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<RunningActivity>> AllAsync(CoreUserId user, CancellationToken ct = default) => await Of(user).ToListAsync(ct);

    public async Task<IReadOnlyList<RunningActivity>> InAsync(CoreUserId user, DateRange range, CancellationToken ct = default)
    {
        var (from, to) = (range.From, range.To);
        return await Of(user).Where(r => r.StartedAt >= from && r.StartedAt < to).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<string, RunningActivity>> ByExternalIdAsync(CoreUserId user, IReadOnlyCollection<string> externalIds, CancellationToken ct = default) =>
        externalIds.Count == 0 ? new Dictionary<string, RunningActivity>()
            : await db.Runs.Where(r => r.OwnerId == user && r.ExternalActivityId != null && externalIds.Contains(r.ExternalActivityId)).ToDictionaryAsync(r => r.ExternalActivityId!, ct);

    public async Task<IReadOnlyList<RunningActivity>> WithoutSplitsAsync(CoreUserId user, int take, CancellationToken ct = default) =>
        await Of(user).Where(r => r.Source == RunSource.Strava && !r.SplitsRequested).OrderByDescending(r => r.StartedAt).Take(take).ToListAsync(ct);

    public void Add(RunningActivity run) => db.Runs.Add(run);
    public void Remove(RunningActivity run) => db.Runs.Remove(run);

    public async Task RemoveImportedAsync(CoreUserId user, CancellationToken ct = default)
    {
        var imported = await db.Runs.Where(r => r.OwnerId == user && r.Source == RunSource.Strava).ToListAsync(ct);
        foreach (var run in imported) run.Delete(DateTime.UtcNow); // Avisa a los récords; aquí sí se borran del todo.
        db.Runs.RemoveRange(imported);
    }

    private IQueryable<RunningActivity> Of(CoreUserId user) => db.Runs.Where(r => r.OwnerId == user && r.DiscardedAt == null);
}

public class RecordRepository(FitTrackDbContext db) : IRecordRepository
{
    public async Task<IReadOnlyList<PersonalRecord>> ListAsync(CoreUserId user, CancellationToken ct = default) => await Of(user).ToListAsync(ct);
    public async Task<IReadOnlyList<PersonalRecord>> OfExerciseAsync(CoreUserId user, Guid exerciseId, CancellationToken ct = default) => await Of(user).Where(r => r.ExerciseId == exerciseId).ToListAsync(ct);
    public async Task<IReadOnlyList<PersonalRecord>> OfRunningAsync(CoreUserId user, CancellationToken ct = default) => await Of(user).Where(r => r.ExerciseId == null).ToListAsync(ct);
    public async Task<IReadOnlyList<PersonalRecord>> OfSourceAsync(CoreUserId user, Guid sourceId, CancellationToken ct = default) => await Of(user).Where(r => r.SourceId == sourceId).OrderBy(r => r.ExerciseId).ToListAsync(ct);
    public void Add(PersonalRecord record) => db.Records.Add(record);
    public void Remove(PersonalRecord record) => db.Records.Remove(record);

    private IQueryable<PersonalRecord> Of(CoreUserId user) => db.Records.Where(r => r.OwnerId == user);
}

public class StravaConnectionRepository(FitTrackDbContext db) : IStravaConnectionRepository
{
    public Task<StravaConnection?> FindAsync(CoreUserId user, CancellationToken ct = default) => db.StravaConnections.SingleOrDefaultAsync(c => c.OwnerId == user, ct);
    public void Add(StravaConnection connection) => db.StravaConnections.Add(connection);
    public void Remove(StravaConnection connection) => db.StravaConnections.Remove(connection);
}

public class AccessSessionRepository(FitTrackDbContext db) : IAccessSessionRepository
{
    public Task<AccessSession?> FindAsync(string hash, CancellationToken ct = default) => db.AccessSessions.AsNoTracking().SingleOrDefaultAsync(s => s.Hash == hash, ct);

    public async Task AddAsync(AccessSession session, CancellationToken ct = default)
    {
        db.AccessSessions.Add(session);
        await db.SaveChangesAsync(ct);
    }

    public Task RemoveAsync(string hash, CancellationToken ct = default) => db.AccessSessions.Where(s => s.Hash == hash).ExecuteDeleteAsync(ct);

    public Task RemoveFromSsoAsync(string? ssoSession, CoreUserId? user, CancellationToken ct = default) =>
        ssoSession is not null ? db.AccessSessions.Where(s => s.SsoSession == ssoSession).ExecuteDeleteAsync(ct)
        : user is not null ? db.AccessSessions.Where(s => s.UserId == user).ExecuteDeleteAsync(ct)
        : Task.CompletedTask;

    public Task RemoveExpiredAsync(DateTime nowUtc, CancellationToken ct = default) => db.AccessSessions.Where(s => s.ExpiresAt <= nowUtc).ExecuteDeleteAsync(ct);
}
