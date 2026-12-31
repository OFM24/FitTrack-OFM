using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FitTrack.Application.Ports;
using FitTrack.Domain.Common;
using FitTrack.Domain.Running;
using Microsoft.Extensions.Options;

namespace FitTrack.Strava;

/// <summary>API v3 de Strava: https://developers.strava.com/docs/reference/</summary>
public class StravaClient(HttpClient http, IOptions<StravaOptions> options) : IStravaGateway
{
    private const int PageSize = 100;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };
    private readonly StravaOptions _options = options.Value;

    public bool IsConfigured => _options is { ClientId.Length: > 0, ClientSecret.Length: > 0 };
    public bool IsSimulated => false;

    public Uri AuthorizationUrl(string state, Uri returnUrl)
    {
        var (client, back) = (Uri.EscapeDataString(_options.ClientId), Uri.EscapeDataString(returnUrl.AbsoluteUri));
        return new(
            new Uri(_options.OAuthUrl, "authorize"),
            $"?client_id={client}&response_type=code&redirect_uri={back}&approval_prompt=auto&scope=activity:read_all"
                + $"&state={Uri.EscapeDataString(state)}"
        );
    }

    public Task<StravaTokens> ExchangeAsync(string code, CancellationToken ct = default) =>
        TokenAsync(new() { ["grant_type"] = "authorization_code", ["code"] = code }, ct);

    public Task<StravaTokens> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
        TokenAsync(new() { ["grant_type"] = "refresh_token", ["refresh_token"] = refreshToken }, ct);

    public async Task<StravaPage> ListRunsAsync(string accessToken, DateTime after, int page, CancellationToken ct = default)
    {
        var since = new DateTimeOffset(DateTime.SpecifyKind(after, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var found = await GetAsync<List<Activity>>($"athlete/activities?after={since}&page={page}&per_page={PageSize}", accessToken, ct)
            ?? [];
        var runs = found.Where(a => a.SportType is "Run" or "TrailRun" or "VirtualRun").Select(ToRun);
        return new([.. runs], HasMore: found.Count > 0); // Una página puede llegar incompleta sin ser la última.
    }

    public async Task<IReadOnlyList<SplitData>> GetSplitsAsync(string accessToken, string externalId, CancellationToken ct = default)
    {
        var activity = await GetAsync<ActivityDetail>($"activities/{externalId}?include_all_efforts=false", accessToken, ct);
        // El último tramo puede ser de unos pocos metros, o de cero segundos.
        return
        [
            .. (activity?.SplitsMetric ?? [])
                .Where(s => s is { Distance: >= 1, MovingTime: > 0 })
                .Select(s => new SplitData(new Distance(s.Distance), new Duration(s.MovingTime), Round(s.AverageHeartrate))),
        ];
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_options.OAuthUrl, "revoke"))
        {
            Content = new FormUrlEncodedContent([new("token", refreshToken), new("token_type_hint", "refresh_token")]),
        };
        request.Headers.Authorization = new(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"))
        );
        using var response = await SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw Failure(response.StatusCode);
    }

    private async Task<StravaTokens> TokenAsync(Dictionary<string, string> fields, CancellationToken ct)
    {
        (fields["client_id"], fields["client_secret"]) = (_options.ClientId, _options.ClientSecret);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(_options.OAuthUrl, "token"))
        {
            Content = new FormUrlEncodedContent(fields),
        };
        using var response = await SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized)
            throw new StravaAuthorizationException();
        if (!response.IsSuccessStatusCode)
            throw Failure(response.StatusCode);
        var token = await ReadAsync<TokenResponse>(response, ct);
        if (token is not { AccessToken.Length: > 0, RefreshToken.Length: > 0 })
            throw new StravaUnavailableException("Strava ha contestado algo inesperado.");
        return new(
            token.Athlete?.Id,
            token.AccessToken,
            token.RefreshToken,
            DateTimeOffset.FromUnixTimeSeconds(token.ExpiresAt).UtcDateTime,
            token.Scope?.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries)
        );
    }

    private async Task<T?> GetAsync<T>(string path, string accessToken, CancellationToken ct)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(_options.ApiUrl, path));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new StravaAuthorizationException();
        if (!response.IsSuccessStatusCode)
            throw Failure(response.StatusCode);
        return await ReadAsync<T>(response, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(request, ct);
        }
        // El tiempo de espera agotado llega como una cancelación que nadie ha pedido.
        catch (Exception ex) when (ex is HttpRequestException || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new StravaUnavailableException("Strava no responde. Prueba más tarde.", ex);
        }
    }

    private static async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<T>(Json, ct);
        }
        catch (JsonException ex)
        {
            throw new StravaUnavailableException("Strava ha contestado algo inesperado.", ex);
        }
    }

    private static StravaUnavailableException Failure(HttpStatusCode status) =>
        status == HttpStatusCode.TooManyRequests
            ? new StravaRateLimitException()
            : new StravaUnavailableException($"Strava ha fallado (error {(int)status}). Prueba más tarde.");

    /// <summary>1, carrera; 2, tirada larga; 3, entrenamiento de calidad. La referencia de Strava no lo documenta.</summary>
    private static RunType TypeOf(int? workoutType) =>
        workoutType switch
        {
            1 => RunType.Race,
            2 => RunType.LongRun,
            3 => RunType.Intervals,
            _ => RunType.Easy,
        };

    private static StravaRun ToRun(Activity a) =>
        new(
            a.Id.ToString(CultureInfo.InvariantCulture),
            a.Name,
            TypeOf(a.WorkoutType),
            a.StartDate.UtcDateTime,
            a.Distance,
            a.MovingTime,
            a.TotalElevationGain,
            Round(a.AverageHeartrate),
            Round(a.MaxHeartrate)
        );

    private static int? Round(decimal? value) => value is { } v ? (int)Math.Round(v) : null;

    private sealed record TokenResponse(string AccessToken, string RefreshToken, long ExpiresAt, string? Scope, AthleteResponse? Athlete);

    private sealed record AthleteResponse(long Id);

    private sealed record Activity(
        long Id,
        string? Name,
        string? SportType,
        int? WorkoutType,
        DateTimeOffset StartDate,
        decimal Distance,
        int MovingTime,
        decimal? TotalElevationGain,
        decimal? AverageHeartrate,
        decimal? MaxHeartrate
    );

    private sealed record ActivityDetail(List<Split>? SplitsMetric);

    private sealed record Split(decimal Distance, int MovingTime, decimal? AverageHeartrate);
}
