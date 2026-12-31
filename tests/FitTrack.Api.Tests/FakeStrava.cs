using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using System.Web;

namespace FitTrack.Api.Tests;

/// <summary>La API de Strava en memoria, con las mismas rutas y formas que la real. Se prueba así el cliente de verdad.</summary>
public sealed class FakeStrava : HttpMessageHandler
{
    public List<JsonObject> Activities { get; } = [];
    public Dictionary<long, JsonArray> Splits { get; } = [];
    public string GrantedScope = "read activity:read_all";
    public int ExpiresInHours = 6,
        Refreshes,
        DetailRequests,
        Revocations;
    public int? FailWith,
        FailDetailsWith;

    /// <summary>Cuántas carreras contesta antes de empezar a fallar.</summary>
    public int DetailsBeforeFailing;
    private string _access = "acceso-1",
        _refresh = "refresco-1";

    public void Add(long id, string sport, DateTime start, decimal meters, int seconds, int? workoutType = null) =>
        Activities.Add(
            new()
            {
                ["id"] = id,
                ["name"] = $"Actividad {id}",
                ["sport_type"] = sport,
                ["workout_type"] = workoutType,
                ["start_date"] = start.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                ["distance"] = meters,
                ["moving_time"] = seconds,
                ["elapsed_time"] = seconds + 60,
                ["total_elevation_gain"] = 42.4,
                ["average_heartrate"] = 151.6,
                ["max_heartrate"] = 172.0,
            }
        );

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var uri = request.RequestUri!;
        if (uri.AbsolutePath == "/oauth/token")
        {
            var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(ct));
            Assert.Equal(("77", "secreto-strava"), (form["client_id"], form["client_secret"]));
            var first = form["grant_type"] == "authorization_code";
            if (first ? form["code"] != "codigo-strava" : form["refresh_token"] != _refresh)
                return new(HttpStatusCode.BadRequest);
            if (!first)
                (_access, _refresh) = ($"acceso-{++Refreshes + 1}", $"refresco-{Refreshes + 1}"); // Como Strava, invalida el anterior.
            var token = new JsonObject
            {
                ["token_type"] = "Bearer",
                ["access_token"] = _access,
                ["refresh_token"] = _refresh,
                ["expires_at"] = DateTimeOffset.UtcNow.AddHours(first ? ExpiresInHours : 6).ToUnixTimeSeconds(),
            };
            if (first)
                (token["athlete"], token["scope"]) = (new JsonObject { ["id"] = 9_000_000_001 }, GrantedScope);
            return Json(token);
        }
        if (uri.AbsolutePath == "/oauth/revoke")
        {
            Assert.Equal("Basic", request.Headers.Authorization!.Scheme);
            Revocations++;
            return new(HttpStatusCode.OK);
        }
        if (request.Headers.Authorization?.Parameter != _access)
            return new(HttpStatusCode.Unauthorized);
        if (FailWith is { } status)
            return new((HttpStatusCode)status);
        var query = HttpUtility.ParseQueryString(uri.Query);
        if (uri.AbsolutePath == "/api/v3/athlete/activities")
        {
            var after = DateTimeOffset.FromUnixTimeSeconds(long.Parse(query["after"]!));
            var (page, size) = (int.Parse(query["page"]!), int.Parse(query["per_page"]!));
            return Json(
                new JsonArray([
                    .. Activities
                        .Where(a => DateTimeOffset.Parse(a["start_date"]!.GetValue<string>()) > after)
                        .Skip((page - 1) * size)
                        .Take(size)
                        .Select(a => a.DeepClone()),
                ])
            );
        }
        DetailRequests++;
        if (FailDetailsWith is { } error && DetailsBeforeFailing-- <= 0)
            return new((HttpStatusCode)error);
        var id = long.Parse(uri.Segments[^1]);
        return Json(new JsonObject { ["id"] = id, ["splits_metric"] = Splits.GetValueOrDefault(id)?.DeepClone() });
    }

    private static HttpResponseMessage Json(JsonNode value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(value.ToJsonString(), Encoding.UTF8, "application/json") };
}
