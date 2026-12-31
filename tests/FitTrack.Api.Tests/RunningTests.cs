using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Web;
using static System.Net.HttpStatusCode;

namespace FitTrack.Api.Tests;

[Collection(ApiCollection.Name)]
public class RunningTests(ApiFactory api)
{
    private static async Task<string> ConnectAsync(
        HttpClient http,
        string code = "codigo-strava",
        string? state = null,
        string scope = "read,activity:read_all"
    )
    {
        var url = new Uri((await http.SendAsync("/strava/conectar")).Text("url"));
        Assert.Equal("/oauth/authorize", url.AbsolutePath);
        var q = HttpUtility.ParseQueryString(url.Query);
        Assert.Equal(("77", "activity:read_all", "http://localhost/api/strava/vuelta"), (q["client_id"], q["scope"], q["redirect_uri"]));
        return (
            await http.GetAsync($"/api/strava/vuelta?code={code}&scope={scope}&state={Uri.EscapeDataString(state ?? q["state"]!)}")
        ).Headers.Location!.ToString();
    }

    private void Reset()
    {
        api.Strava.Activities.Clear();
        api.Strava.Splits.Clear();
        (api.Strava.FailWith, api.Strava.FailDetailsWith, api.Strava.DetailsBeforeFailing) = (null, null, 0);
        (api.Strava.ExpiresInHours, api.Strava.GrantedScope) = (6, "read activity:read_all");
    }

    [Fact]
    public async Task Una_carrera_manual_calcula_el_ritmo_las_zonas_y_los_records()
    {
        var (http, other) = (await api.AthleteAsync(), await api.AthleteAsync());
        await http.PutAsJsonAsync("/api/perfil", new { preferredUnit = "Kg", heartRateZones = new[] { 120, 140, 160, 175 } }).JsonAsync();
        object Run(int seconds, int daysAgo) =>
            new
            {
                type = "Race",
                title = "10K",
                startedAt = DateTime.UtcNow.AddDays(-daysAgo),
                meters = 10000,
                seconds,
                elevationGain = 85,
                averageHeartRate = 165,
                maxHeartRate = 181,
                splits = Enumerable.Repeat(new { meters = 1000, seconds = seconds / 10 }, 10),
            };
        var run = await http.SendAsync("/carreras", Run(3000, 3));
        Assert.Equal((300m, 4m, 10), (run.Number("paceSeconds"), run.Number("heartRateZone"), run["splits"]!.AsArray().Count));
        await http.SendAsync("/carreras", Run(2700, 1));
        async Task<decimal[]> Best10K() =>
            [
                .. (await http.ReadAsync("/records"))["history"]!
                    .AsArray()
                    .Where(r => r!.Text("kind") == "Fastest10K")
                    .Select(r => r!.Number("value")),
            ];
        Assert.Equal([2700m, 3000m], await Best10K());

        var path = $"/api/carreras/{run.Text("id")}";
        Assert.Equal(2600m, (await http.PutAsJsonAsync(path, Run(2600, 3)).JsonAsync()).Number("seconds"));
        Assert.Equal([2600m], await Best10K());
        Assert.Equal(NotFound, await other.GetAsync(path).StatusAsync());
        Assert.Equal(NotFound, await other.DeleteAsync(path).StatusAsync());
        await http.DeleteAsync(path).JsonAsync();
        Assert.Equal([2700m], await Best10K());
        Assert.Equal(
            BadRequest,
            await http.PostAsJsonAsync(
                    "/api/carreras",
                    new
                    {
                        type = "Easy",
                        startedAt = DateTime.UtcNow,
                        meters = 0,
                        seconds = 10,
                    }
                )
                .StatusAsync()
        );
        Assert.Equal(
            BadRequest,
            await http.PostAsJsonAsync(
                    "/api/carreras",
                    new
                    {
                        type = "Easy",
                        startedAt = "2026-01-01T10:00:00",
                        meters = 1000,
                        seconds = 300,
                    }
                )
                .StatusAsync()
        ); // Sin zona horaria.
    }

    [Fact]
    public async Task Importar_de_Strava_es_idempotente()
    {
        Reset();
        var http = await api.AthleteAsync();
        Assert.Equal(BadRequest, await http.PostAsJsonAsync("/api/strava/sincronizar", new { }).StatusAsync()); // Sin conectar.
        Assert.Equal("/#/correr/strava-conectado", await ConnectAsync(http));
        var now = DateTime.UtcNow;
        api.Strava.Add(9_000_000_123, "Run", now.AddDays(-3), 10020.4m, 3000, workoutType: 1);
        api.Strava.Add(9_000_000_124, "TrailRun", now.AddDays(-2), 15000, 5400, workoutType: 2);
        api.Strava.Add(9_000_000_125, "Ride", now.AddDays(-2), 40000, 5400);
        api.Strava.Add(9_000_000_126, "Run", now.AddDays(-1), 0, 0); // Grabación fallida.
        api.Strava.Splits[9_000_000_123] =
        [
            .. Enumerable
                .Range(0, 10)
                .Select(i =>
                    (JsonNode)
                        new JsonObject
                        {
                            ["split"] = i + 1,
                            ["distance"] = 1000.5,
                            ["moving_time"] = i == 9 ? 270 : 303,
                            ["elapsed_time"] = 310,
                        }
                ),
            new JsonObject
            {
                ["split"] = 11,
                ["distance"] = 0.4,
                ["moving_time"] = 0,
            },
        ];

        var result = await http.SendAsync("/strava/sincronizar");
        Assert.Equal((2m, 0m, 1m), (result.Number("imported"), result.Number("updated"), result.Number("skipped")));
        var details = api.Strava.DetailRequests;
        for (var i = 0; i < 2; i++)
            Assert.Equal((0m, 0m), ((result = await http.SendAsync("/strava/sincronizar")).Number("imported"), result.Number("updated")));
        Assert.Equal(details, api.Strava.DetailRequests); // Los parciales se piden una vez.
        var runs = (await http.ReadAsync("/carreras")).AsArray();
        Assert.Equal(
            [("9000000124", "LongRun"), ("9000000123", "Race")],
            runs.Select(r => (r!.Text("externalActivityId"), r!.Text("type")))
        );
        Assert.Equal((10, 152m), (runs[1]!["splits"]!.AsArray().Count, runs[1]!.Number("averageHeartRate")));
        Assert.Equal(
            270m,
            (await http.ReadAsync("/records"))["current"]!.AsArray().Single(r => r!.Text("kind") == "Fastest1K")!.Number("value")
        );

        // Lo corregido en Strava se actualiza; lo borrado aquí no vuelve.
        api.Strava.Activities[1]["distance"] = 15500;
        await http.DeleteAsync($"/api/carreras/{runs[1]!.Text("id")}").JsonAsync();
        result = await http.SendAsync("/strava/sincronizar");
        Assert.Equal((0m, 1m), (result.Number("imported"), result.Number("updated")));
        Assert.Equal(15500m, Assert.Single((await http.ReadAsync("/carreras")).AsArray())!.Number("meters"));

        // A la vez, tampoco se duplica.
        api.Strava.Add(9_000_000_127, "Run", now.AddHours(-5), 5000, 1500);
        var statuses = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => http.PostAsJsonAsync("/api/strava/sincronizar", new { }).StatusAsync())
        );
        Assert.Contains(OK, statuses);
        Assert.All(statuses, s => Assert.True(s is OK or Conflict, s.ToString()));
        Assert.Equal(1, await api.QueryAsync<long>("SELECT COUNT(*) FROM running_activities WHERE external_activity_id = '9000000127'"));
    }

    [Fact]
    public async Task Strava_solo_se_conecta_desde_el_mismo_usuario_y_con_permiso_de_lectura()
    {
        Reset();
        var (ana, luis) = (await api.AthleteAsync(), await api.AthleteAsync());
        var state = HttpUtility.ParseQueryString(new Uri((await luis.SendAsync("/strava/conectar")).Text("url")).Query)["state"]!;
        Assert.Equal("/#/correr/strava-error", await ConnectAsync(ana, state: state));
        Assert.Equal("/#/correr/strava-error", await ConnectAsync(ana, state: "inventado"));
        Assert.Equal("/#/correr/strava-error", await ConnectAsync(ana, code: "caducado"));
        api.Strava.GrantedScope = "read";
        Assert.Equal("/#/correr/strava-sin-permiso", await ConnectAsync(ana, scope: "read"));
        Assert.Equal(
            "/#/correr/strava-cancelado",
            (await ana.GetAsync("/api/strava/vuelta?error=access_denied")).Headers.Location!.ToString()
        );
        Assert.False((await ana.ReadAsync("/strava"))["connected"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Los_tokens_se_cifran_se_renuevan_y_se_retiran()
    {
        Reset();
        api.Strava.ExpiresInHours = 0;
        var id = Guid.NewGuid();
        var http = await api.AthleteAsync(id);
        await ConnectAsync(http);
        Assert.Equal(
            0,
            await api.QueryAsync<long>(
                "SELECT COUNT(*) FROM strava_connections WHERE access_token LIKE '%acceso%' OR refresh_token LIKE '%refresco%'"
            )
        );
        var refreshes = api.Strava.Refreshes;
        api.Strava.Add(1, "Run", DateTime.UtcNow.AddDays(-1), 5000, 1500);
        await http.SendAsync("/strava/sincronizar");
        await http.SendAsync("/strava/sincronizar");
        Assert.Equal(refreshes + 1, api.Strava.Refreshes);

        api.Strava.Add(2, "Run", DateTime.UtcNow.AddDays(-2), 10000, 2900);
        await http.SendAsync("/strava/sincronizar");
        var hidden = (await http.ReadAsync("/carreras"))[1]!.Text("id");
        await http.DeleteAsync($"/api/carreras/{hidden}").JsonAsync();
        Assert.NotEmpty((await http.ReadAsync("/records"))["history"]!.AsArray());

        await http.DeleteAsync("/api/strava?borrarCarreras=true").JsonAsync();
        Assert.Equal(1, api.Strava.Revocations);
        Assert.Empty((await http.ReadAsync("/carreras")).AsArray());
        Assert.Empty((await http.ReadAsync("/records"))["history"]!.AsArray());
        // Tampoco quedan las que estaban ocultas.
        Assert.Equal(0, await api.QueryAsync<long>($"SELECT COUNT(*) FROM running_activities WHERE owner_id = '{id}'"));
    }

    [Fact]
    public async Task Si_Strava_corta_o_falla_se_conserva_lo_importado()
    {
        Reset();
        var http = await api.AthleteAsync();
        await ConnectAsync(http);
        api.Strava.Add(500, "Run", DateTime.UtcNow.AddDays(-1), 5000, 1500);
        api.Strava.FailDetailsWith = 429;
        var result = await http.SendAsync("/strava/sincronizar");
        Assert.Equal((1m, true), (result.Number("imported"), result["rateLimited"]!.GetValue<bool>()));
        api.Strava.FailDetailsWith = null;
        api.Strava.Splits[500] =
        [
            .. Enumerable
                .Range(1, 5)
                .Select(i =>
                    (JsonNode)
                        new JsonObject
                        {
                            ["split"] = i,
                            ["distance"] = 1000,
                            ["moving_time"] = 300,
                        }
                ),
        ];
        await http.SendAsync("/strava/sincronizar");
        Assert.Equal(5, (await http.ReadAsync("/carreras"))[0]!["splits"]!.AsArray().Count);

        api.Strava.FailWith = 500;
        Assert.Equal(ServiceUnavailable, await http.PostAsJsonAsync("/api/strava/sincronizar", new { }).StatusAsync());
        api.Strava.FailWith = 401;
        Assert.Equal(BadRequest, await http.PostAsJsonAsync("/api/strava/sincronizar", new { }).StatusAsync());
    }

    [Theory]
    [InlineData(500, ServiceUnavailable)]
    [InlineData(401, BadRequest)]
    public async Task Si_Strava_cae_al_pedir_los_parciales_se_guardan_los_ya_descargados(int failure, HttpStatusCode expected)
    {
        Reset();
        var http = await api.AthleteAsync();
        await ConnectAsync(http);
        foreach (var (id, daysAgo) in new[] { (601, 1), (602, 2), (603, 3) })
        {
            api.Strava.Add(id, "Run", DateTime.UtcNow.AddDays(-daysAgo), 1000, 300);
            api.Strava.Splits[id] =
            [
                new JsonObject
                {
                    ["split"] = 1,
                    ["distance"] = 1000,
                    ["moving_time"] = 300,
                },
            ];
        }
        (api.Strava.FailDetailsWith, api.Strava.DetailsBeforeFailing) = (failure, 2);
        Assert.Equal(expected, await http.PostAsJsonAsync("/api/strava/sincronizar", new { }).StatusAsync());
        async Task<IEnumerable<int>> SplitsAsync() =>
            (await http.ReadAsync("/carreras")).AsArray().Select(r => r!["splits"]!.AsArray().Count);
        Assert.Equal([1, 1, 0], await SplitsAsync()); // De la más reciente a la más antigua, como se piden.

        api.Strava.FailDetailsWith = null;
        var details = api.Strava.DetailRequests;
        await http.SendAsync("/strava/sincronizar");
        Assert.Equal([1, 1, 1], await SplitsAsync());
        Assert.Equal(details + 1, api.Strava.DetailRequests); // Solo se vuelve a pedir el que faltaba.
    }
}
