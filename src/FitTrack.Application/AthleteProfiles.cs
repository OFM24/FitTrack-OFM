using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Workouts;

namespace FitTrack.Application;

public sealed record ProfileData(
    WeightUnit PreferredUnit,
    WeightView? BodyWeight = null,
    IReadOnlyList<int>? HeartRateZones = null,
    IReadOnlyList<int>? PaceZones = null
);

public class AthleteProfiles(IAthleteRepository athletes, IUnitOfWork unit, TimeProvider clock)
{
    /// <summary>Crea el perfil la primera vez que alguien llega desde el SSO.</summary>
    public async Task EnsureAsync(CoreUserId user, CancellationToken ct = default)
    {
        if (await athletes.FindAsync(user, ct) is not null)
            return;
        athletes.Add(new AthleteProfile(user, clock.Now()));
        try
        {
            await unit.SaveAsync(ct);
        }
        catch (ConflictException) { } // Ha entrado a la vez por otra pestaña: ya existe.
    }

    public async Task<ProfileData> GetAsync(CoreUserId user, CancellationToken ct = default)
    {
        var p = await athletes.GetAsync(user, ct);
        return new(p.PreferredUnit, WeightView.Of(p.BodyWeight), p.HeartRateZones?.Limits, p.PaceZones?.Limits);
    }

    public async Task UpdateAsync(CoreUserId user, ProfileData data, CancellationToken ct = default)
    {
        var profile = await athletes.GetAsync(user, ct);
        profile.Update(
            data.PreferredUnit,
            data.BodyWeight is { } w ? new Weight(w.Value, w.Unit) : null,
            data.HeartRateZones is { Count: > 0 } hr ? new HeartRateZones(hr) : null,
            data.PaceZones is { Count: > 0 } pace ? new PaceZones(pace) : null
        );
        await unit.SaveAsync(ct);
    }
}

internal static class Shared
{
    public static DateTime Now(this TimeProvider clock) => clock.GetUtcNow().UtcDateTime;

    public static async Task<AthleteProfile> GetAsync(this IAthleteRepository athletes, CoreUserId user, CancellationToken ct) =>
        await athletes.FindAsync(user, ct) ?? throw new NotFoundException("Tu perfil no existe. Vuelve a entrar.");

    public static async Task<WorkoutSession> GetAsync(this IWorkoutRepository workouts, CoreUserId user, Guid id, CancellationToken ct) =>
        await workouts.FindAsync(user, id, ct) ?? throw new NotFoundException("La sesión no existe.");
}
