using FitTrack.Application.Ports;
using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using FitTrack.Domain.Running;
using Microsoft.Extensions.Logging;

namespace FitTrack.Application;

public sealed record StravaStatus(bool Available, bool Simulated, bool Connected, DateTime? LastSyncAt);

/// <param name="Skipped">Carreras con datos imposibles, que no se pueden guardar.</param>
/// <param name="RateLimited">Strava ha cortado antes de terminar: lo que falta llegará en la siguiente.</param>
public sealed record SyncResult(int Imported, int Updated, int Skipped, bool RateLimited);

/// <summary>Conecta con Strava e importa carreras. Repetirlo no duplica nada.</summary>
public class StravaSync(
    IStravaGateway strava,
    IStravaConnectionRepository connections,
    IRunRepository runs,
    ISecretProtector protector,
    IUnitOfWork unit,
    TimeProvider clock,
    ILogger<StravaSync> log
)
{
    private static readonly TimeSpan FirstImport = TimeSpan.FromDays(730);

    /// <summary>Se relee lo reciente: hay relojes que suben las carreras días después, y títulos o distancias que se corrigen.</summary>
    private static readonly TimeSpan Overlap = TimeSpan.FromDays(14);

    /// <summary>Cada carrera cuesta una petición y el cupo es de toda la aplicación: las demás esperan a la siguiente.</summary>
    private const int SplitsPerSync = 30;

    public async Task<StravaStatus> StatusAsync(CoreUserId user, CancellationToken ct = default)
    {
        var connection = await connections.FindAsync(user, ct);
        return new(strava.IsConfigured, strava.IsSimulated, connection is not null, connection?.LastSyncAt);
    }

    public Uri AuthorizationUrl(string state, Uri returnUrl)
    {
        EnsureConfigured();
        return strava.AuthorizationUrl(state, returnUrl);
    }

    /// <param name="grantedScopes">Los que devuelve Strava al volver: el usuario puede desmarcar alguno.</param>
    public async Task ConnectAsync(CoreUserId user, string code, IReadOnlyCollection<string> grantedScopes, CancellationToken ct = default)
    {
        EnsureConfigured();
        var tokens = await strava.ExchangeAsync(code, ct);
        var canRead = (tokens.Scopes ?? grantedScopes).Any(s => s is "activity:read" or "activity:read_all");
        if (!canRead)
            throw new DomainException(
                "Strava no ha dado permiso para leer tus actividades. Conéctala de nuevo y deja marcada esa casilla."
            );
        var athlete = tokens.AthleteId ?? throw new StravaUnavailableException("Strava no ha indicado de quién es la cuenta.");
        var (access, refresh) = Protect(user, tokens);
        if (await connections.FindAsync(user, ct) is { } existing)
            existing.Reconnect(athlete, access, refresh, tokens.ExpiresAt);
        else
            connections.Add(new StravaConnection(user, athlete, access, refresh, tokens.ExpiresAt, clock.Now()));
        await unit.SaveAsync(ct);
    }

    public async Task DisconnectAsync(CoreUserId user, bool deleteRuns, CancellationToken ct = default)
    {
        if (await connections.FindAsync(user, ct) is { } connection)
        {
            try
            {
                await strava.RevokeAsync(protector.Unprotect(connection.RefreshToken, Context(user)), ct);
            }
            // Si Strava no responde, aquí se olvida igual; el usuario puede retirar el permiso desde su cuenta.
            catch (DomainException ex)
            {
                log.LogWarning(ex, "Strava no ha confirmado la retirada del permiso.");
            }
            connections.Remove(connection);
        }
        if (deleteRuns)
        {
            foreach (var run in await runs.ImportedAsync(user, ct))
            {
                run.Delete(clock.Now()); // Avisa a los récords. Sola la ocultaría; aquí se quita del todo.
                runs.Remove(run);
            }
        }
        await unit.SaveAsync(ct);
    }

    public async Task<SyncResult> SyncAsync(CoreUserId user, CancellationToken ct = default)
    {
        EnsureConfigured();
        var connection = await connections.FindAsync(user, ct) ?? throw new DomainException("Conecta antes tu cuenta de Strava.");
        var now = clock.Now();
        var token = await AccessTokenAsync(user, connection, now, ct);
        var result = new SyncResult(0, 0, 0, false);
        try
        {
            var after = connection.LastSyncAt is { } last ? last - Overlap : now - FirstImport;
            var more = true;
            for (var page = 1; more; page++)
            {
                (var found, more) = await strava.ListRunsAsync(token, after, page, ct);
                result = await ImportAsync(user, found, result, now, ct);
            }
            connection.MarkSynced(now);
            await unit.SaveAsync(ct);
            await AttachSplitsAsync(user, token, ct);
        }
        catch (StravaRateLimitException)
        {
            return result with { RateLimited = true };
        }
        return result;
    }

    /// <summary>Guarda una página de carreras.</summary>
    /// <returns>Lo que llevaba la sincronización más lo de esta página.</returns>
    private async Task<SyncResult> ImportAsync(
        CoreUserId user,
        IReadOnlyList<StravaRun> found,
        SyncResult soFar,
        DateTime now,
        CancellationToken ct
    )
    {
        var (imported, updated, skipped) = (0, 0, 0);
        var known = await runs.ByExternalIdAsync(user, [.. found.Select(r => r.ExternalId)], ct);
        foreach (var run in found.DistinctBy(r => r.ExternalId))
        {
            try
            {
                var metrics = new RunMetrics(
                    run.StartedAt,
                    new Distance(run.Meters),
                    new Duration(run.MovingSeconds),
                    run.ElevationGain,
                    run.AverageHeartRate,
                    run.MaxHeartRate
                );
                if (!known.TryGetValue(run.ExternalId, out var existing))
                {
                    runs.Add(RunningActivity.ImportFromStrava(user, run.ExternalId, Shorten(run.Title), run.Type, metrics, now));
                    imported++;
                }
                else if (existing.DiscardedAt is null && existing.Refresh(metrics, now))
                    updated++;
            }
            catch (DomainException ex)
            {
                skipped++;
                log.LogInformation("No se importa la actividad {ExternalId} de Strava: {Reason}", run.ExternalId, ex.Message);
            }
        }
        await unit.SaveAsync(ct);
        return soFar with { Imported = soFar.Imported + imported, Updated = soFar.Updated + updated, Skipped = soFar.Skipped + skipped };
    }

    /// <summary>
    /// Pide los parciales que faltan. Si Strava corta, falla o se cancela a mitad, guarda los que ya ha dado: pedirlos otra vez
    /// gastaría cupo.
    /// </summary>
    private async Task AttachSplitsAsync(CoreUserId user, string token, CancellationToken ct)
    {
        var pending = await runs.WithoutSplitsAsync(user, SplitsPerSync, ct);
        try
        {
            foreach (var run in pending)
            {
                try
                {
                    run.AttachSplits(await strava.GetSplitsAsync(token, run.ExternalActivityId!, ct));
                }
                catch (DomainException ex) when (ex is not (StravaUnavailableException or StravaAuthorizationException))
                {
                    run.AttachSplits([]); // Parciales incoherentes: vale sin ellos.
                }
            }
        }
        finally
        {
            await unit.SaveAsync(CancellationToken.None);
        }
    }

    private async Task<string> AccessTokenAsync(CoreUserId user, StravaConnection connection, DateTime now, CancellationToken ct)
    {
        if (!connection.NeedsRenewal(now))
            return protector.Unprotect(connection.AccessToken, Context(user));
        var tokens = await strava.RefreshAsync(protector.Unprotect(connection.RefreshToken, Context(user)), ct);
        var (access, refresh) = Protect(user, tokens);
        connection.Renew(access, refresh, tokens.ExpiresAt);
        await unit.SaveAsync(ct); // Antes de usarlo: el anterior ya no vale.
        return tokens.AccessToken;
    }

    private (string Access, string Refresh) Protect(CoreUserId user, StravaTokens t) =>
        (protector.Protect(t.AccessToken, Context(user)), protector.Protect(t.RefreshToken, Context(user)));

    private static string Context(CoreUserId user) => $"strava|{user}";

    private static string? Shorten(string? title) =>
        title?.Trim() is { Length: > RunningActivity.TitleMax } t ? t[..RunningActivity.TitleMax] : title;

    private void EnsureConfigured()
    {
        if (!strava.IsConfigured)
            throw new DomainException("La conexión con Strava no está configurada en este servidor.");
    }
}
