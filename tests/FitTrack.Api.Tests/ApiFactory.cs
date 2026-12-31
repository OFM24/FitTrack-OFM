using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.Web;
using Artifact.FitTrack.MySql.Context;
using FitTrack.Application.Ports;
using FitTrack.Strava;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using MySqlConnector;
using Testcontainers.MySql;

namespace FitTrack.Api.Tests;

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}

/// <summary>
/// La aplicación completa con una base de datos vacía. Usa el servidor de FITTRACK_TEST_MYSQL (cadena sin base de datos)
/// o, si no está definida, un contenedor de Docker.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private MySqlContainer? _container;
    public string Connection { get; private set; } = "";
    private Dictionary<string, string> _settings = [];
    public FakeSso Sso { get; } = new();
    public FakeStrava Strava { get; } = new();
    public QueryCounter Queries { get; } = new();

    public async Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("FITTRACK_TEST_MYSQL");
        if (string.IsNullOrEmpty(server))
        {
            _container = new MySqlBuilder("mysql:8.4").WithUsername("root").Build();
            await _container.StartAsync();
            server = _container.GetConnectionString();
        }
        Connection = new MySqlConnectionStringBuilder(server)
        {
            Database = "fittrack_test_" + Guid.NewGuid().ToString("N"),
        }.ConnectionString;
    }

    /// <summary>Otra instancia con la misma base de datos y ajustes distintos.</summary>
    public ApiFactory With(Dictionary<string, string> settings) => new() { Connection = Connection, _settings = settings };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (
            var (key, value) in new Dictionary<string, string>
            {
                ["ConnectionStrings:FitTrack"] = Connection,
                ["FitTrack:MasterKey"] = Convert.ToBase64String(new byte[32]),
                ["FitTrack:Sso:Authority"] = FakeSso.Url,
                ["FitTrack:Sso:ClientId"] = "fittrack",
                ["FitTrack:Sso:ClientSecret"] = "secreto-sso",
                ["FitTrack:Strava:ClientId"] = "77",
                ["FitTrack:Strava:ClientSecret"] = "secreto-strava",
            }.Concat(_settings)
        )
            builder.UseSetting(key, value);
        builder.ConfigureTestServices(s =>
        {
            s.ConfigureDbContext<FitTrackDbContext>(o => o.AddInterceptors(Queries));
            s.AddHttpClient<IStravaGateway, StravaClient>()
                .ConfigurePrimaryHttpMessageHandler(() => Strava)
                .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
            s.PostConfigure<OpenIdConnectOptions>("Sso", o =>
            {
                o.Backchannel = new HttpClient(Sso);
                o.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                    FakeSso.Url + ".well-known/openid-configuration",
                    new OpenIdConnectConfigurationRetriever(),
                    o.Backchannel
                );
            });
        });
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await using (var scope = Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<FitTrackDbContext>().Database.EnsureDeletedAsync();
        await base.DisposeAsync();
        if (_container is not null)
            await _container.DisposeAsync();
    }

    public HttpClient Anonymous()
    {
        var http = CreateClient(new() { AllowAutoRedirect = false });
        http.DefaultRequestHeaders.Add("X-Requested-With", "tests");
        return http;
    }

    /// <summary>Va al SSO y vuelve, como un navegador. Devuelve a dónde acaba.</summary>
    public async Task<string> EnterAsync(HttpClient http, Guid user, string session = "s", params string[] roles)
    {
        var go = await http.GetAsync("/api/sso/entrar");
        Assert.Equal(HttpStatusCode.Redirect, go.StatusCode);
        var q = HttpUtility.ParseQueryString(go.Headers.Location!.Query);
        Assert.Equal(
            ("code", "fittrack", "S256", "openid profile roles"),
            (q["response_type"], q["client_id"], q["code_challenge_method"], q["scope"])
        );
        (Sso.Person, Sso.Nonce, Sso.Challenge) = ((user, "Ana Núñez", roles, session), q["nonce"], q["code_challenge"]);
        return (await http.GetAsync($"/api/sso/vuelta?code=codigo&state={Uri.EscapeDataString(q["state"]!)}")).Headers.Location!.ToString();
    }

    /// <summary>Un usuario nuevo con la sesión abierta.</summary>
    public async Task<HttpClient> AthleteAsync(Guid? id = null)
    {
        var http = Anonymous();
        Assert.Equal("/", await EnterAsync(http, id ?? Guid.NewGuid(), Guid.NewGuid().ToString(), "atleta"));
        return http;
    }

    public async Task<T> QueryAsync<T>(string sql)
    {
        await using var connection = new MySqlConnection(Connection);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        return (T)Convert.ChangeType((await command.ExecuteScalarAsync())!, typeof(T));
    }

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new MySqlConnection(Connection);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}

public static class HttpExtensions
{
    public static async Task<JsonNode> JsonAsync(this Task<HttpResponseMessage> request)
    {
        var response = await request;
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return text.Length == 0 ? new JsonObject() : JsonNode.Parse(text)!;
    }

    public static Task<JsonNode> ReadAsync(this HttpClient http, string path) => http.GetAsync("/api" + path).JsonAsync();

    public static Task<JsonNode> SendAsync(this HttpClient http, string path, object? body = null) =>
        http.PostAsJsonAsync("/api" + path, body ?? new { }).JsonAsync();

    public static async Task<HttpStatusCode> StatusAsync(this Task<HttpResponseMessage> request) => (await request).StatusCode;

    public static async Task<string> ExerciseAsync(this HttpClient http, string name) =>
        (await http.ReadAsync("/ejercicios")).AsArray().Single(e => e!["name"]!.GetValue<string>() == name)!.Text("id");

    public static string Text(this JsonNode node, string property) => node[property]!.GetValue<string>();

    public static decimal Number(this JsonNode node, string property) => node[property]!.GetValue<decimal>();

    public static object Kg(decimal value) => new { value, unit = "Kg" };
}
