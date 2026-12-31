using FitTrack.Domain.Common;

namespace FitTrack.Domain.Running;

/// <summary>Permiso que un usuario ha dado para leer sus carreras de Strava. Los tokens llegan ya cifrados.</summary>
public class StravaConnection : AggregateRoot
{
    private StravaConnection() { }

    public StravaConnection(CoreUserId owner, long athleteId, string accessToken, string refreshToken, DateTime expiresAt, DateTime nowUtc)
    {
        (OwnerId, ConnectedAt) = (owner, nowUtc);
        Reconnect(athleteId, accessToken, refreshToken, expiresAt);
    }

    public CoreUserId OwnerId { get; private set; } = null!;
    public long AthleteId { get; private set; }
    public string AccessToken { get; private set; } = null!;
    public string RefreshToken { get; private set; } = null!;
    public DateTime ExpiresAt { get; private set; }
    public DateTime ConnectedAt { get; private set; }
    public DateTime? LastSyncAt { get; private set; }

    /// <summary>Con otra cuenta de Strava, la siguiente sincronización empieza de cero.</summary>
    public void Reconnect(long athleteId, string accessToken, string refreshToken, DateTime expiresAt)
    {
        if (athleteId != AthleteId)
            LastSyncAt = null;
        AthleteId = athleteId;
        Renew(accessToken, refreshToken, expiresAt);
    }

    /// <summary>Strava invalida el refresh token anterior en cada renovación: hay que guardar siempre el último.</summary>
    public void Renew(string accessToken, string refreshToken, DateTime expiresAt) =>
        (AccessToken, RefreshToken, ExpiresAt) = (accessToken, refreshToken, expiresAt);

    public bool NeedsRenewal(DateTime nowUtc) => ExpiresAt <= nowUtc.AddMinutes(5);

    public void MarkSynced(DateTime nowUtc) => LastSyncAt = nowUtc;
}
