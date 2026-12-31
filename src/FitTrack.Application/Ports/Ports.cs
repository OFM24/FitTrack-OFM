using FitTrack.Domain.Common;
using FitTrack.Domain.Running;

namespace FitTrack.Application.Ports;

/// <summary>Cifra lo que no puede leerse aunque alguien copie la base de datos.</summary>
public interface ISecretProtector
{
    /// <param name="context">Hace falta el mismo para descifrar: un valor copiado a otra fila no sirve.</param>
    string Protect(string plain, string context);
    string Unprotect(string cipher, string context);
}

/// <param name="Scopes">Null si Strava no los indica, como al renovar.</param>
public sealed record StravaTokens(
    long? AthleteId,
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    IReadOnlyCollection<string>? Scopes
);

public sealed record StravaRun(
    string ExternalId,
    string? Title,
    RunType Type,
    DateTime StartedAt,
    decimal Meters,
    int MovingSeconds,
    decimal? ElevationGain,
    int? AverageHeartRate,
    int? MaxHeartRate
);

public sealed record StravaPage(IReadOnlyList<StravaRun> Runs, bool HasMore);

/// <summary>Puerto hacia Strava. Lo implementan el cliente real y uno simulado para trabajar sin credenciales.</summary>
public interface IStravaGateway
{
    /// <summary>False si faltan las credenciales: el resto de la aplicación funciona igual.</summary>
    bool IsConfigured { get; }
    bool IsSimulated { get; }
    Uri AuthorizationUrl(string state, Uri returnUrl);
    Task<StravaTokens> ExchangeAsync(string code, CancellationToken ct = default);
    Task<StravaTokens> RefreshAsync(string refreshToken, CancellationToken ct = default);

    /// <summary>Carreras posteriores a la fecha. Las demás actividades se omiten.</summary>
    Task<StravaPage> ListRunsAsync(string accessToken, DateTime after, int page, CancellationToken ct = default);

    /// <summary>Parciales por kilómetro; vacío si no tiene o si la actividad ya no existe.</summary>
    Task<IReadOnlyList<SplitData>> GetSplitsAsync(string accessToken, string externalId, CancellationToken ct = default);
    Task RevokeAsync(string refreshToken, CancellationToken ct = default);
}

/// <summary>Strava no responde o ha contestado algo inesperado.</summary>
public class StravaUnavailableException(string message, Exception? inner = null) : DomainException(message, inner);

/// <summary>Se ha gastado el cupo de peticiones, que comparte toda la aplicación.</summary>
public class StravaRateLimitException()
    : StravaUnavailableException("Strava ha limitado las peticiones. Prueba de nuevo dentro de 15 minutos.");

/// <summary>El usuario ha retirado el permiso, o ha dejado de valer.</summary>
public class StravaAuthorizationException() : DomainException("Strava ya no autoriza el acceso. Vuelve a conectar tu cuenta.");
