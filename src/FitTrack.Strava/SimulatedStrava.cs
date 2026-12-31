using System.Globalization;
using FitTrack.Application.Ports;
using FitTrack.Domain.Common;
using FitTrack.Domain.Running;

namespace FitTrack.Strava;

/// <summary>Una cuenta inventada con dieciséis carreras, siempre las mismas. No sale a internet.</summary>
public class SimulatedStrava(TimeProvider clock) : IStravaGateway
{
    private const int Runs = 16;
    private readonly DateTime _today = clock.GetUtcNow().UtcDateTime.Date;

    public bool IsConfigured => true;
    public bool IsSimulated => true;

    /// <summary>En lugar de ir a Strava, vuelve directamente con un código.</summary>
    public Uri AuthorizationUrl(string state, Uri returnUrl) =>
        new($"{returnUrl}?code=simulado&scope=read,activity:read_all&state={Uri.EscapeDataString(state)}");

    public Task<StravaTokens> ExchangeAsync(string code, CancellationToken ct = default) => Task.FromResult(Tokens());

    public Task<StravaTokens> RefreshAsync(string refreshToken, CancellationToken ct = default) => Task.FromResult(Tokens());

    public Task<StravaPage> ListRunsAsync(string accessToken, DateTime after, int page, CancellationToken ct = default) =>
        Task.FromResult(
            new StravaPage(page > 1 ? [] : [.. Enumerable.Range(1, Runs).Select(Run).Where(r => r.StartedAt > after)], page == 1)
        );

    public Task<IReadOnlyList<SplitData>> GetSplitsAsync(string accessToken, string externalId, CancellationToken ct = default)
    {
        var run = Run(int.Parse(externalId.AsSpan(1), CultureInfo.InvariantCulture));
        var kilometers = (int)(run.Meters / 1000);
        var pace = run.MovingSeconds / (run.Meters / 1000);
        // Empieza algo más lento de lo que acaba, como casi todo el mundo debería.
        return Task.FromResult<IReadOnlyList<SplitData>>([
            .. Enumerable
                .Range(0, kilometers)
                .Select(k => new SplitData(
                    new Distance(1000),
                    new Duration((int)(pace * (1.04m - 0.08m * k / Math.Max(1, kilometers - 1)))),
                    140 + k
                )),
        ]);
    }

    public Task RevokeAsync(string refreshToken, CancellationToken ct = default) => Task.CompletedTask;

    private StravaTokens Tokens() =>
        new(1, "simulado", "simulado", clock.GetUtcNow().UtcDateTime.AddHours(6), ["read", "activity:read_all"]);

    private StravaRun Run(int number)
    {
        var (title, type, meters, pace) = (number % 4) switch
        {
            1 => ("Rodaje suave", RunType.Easy, 8000m, 345),
            2 => ("Series en pista", RunType.Intervals, 6000m, 290),
            3 => ("Tirada larga", RunType.LongRun, 16000m, 350),
            _ => ("Carrera popular", RunType.Race, 10000m, 270),
        };
        var startedAt = _today.AddDays(-3 * (Runs - number) - 1).AddHours(7);
        return new($"9{number:000}", title, type, startedAt, meters, (int)(meters / 1000 * (pace - number)), 40 + number * 5, 150, 175);
    }
}
