using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using FitTrack.Api.Adapters;
using FitTrack.Api.Security;
using FitTrack.Application;
using FitTrack.Application.Ports;
using FitTrack.Domain.Common;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Endpoints;

public static class StravaEndpoints
{
    private const string StateCookie = "fittrack-strava",
        Return = "/api/strava/vuelta";
    private static readonly TimeSpan StateLength = TimeSpan.FromMinutes(10);

    public static void MapStrava(this RouteGroupBuilder api)
    {
        var g = api.MapGroup("/strava");
        g.MapGet("/", (ClaimsPrincipal me, StravaSync use, CancellationToken ct) => use.StatusAsync(me.Id(), ct));
        g.MapPost("/sincronizar", (ClaimsPrincipal me, StravaSync use, CancellationToken ct) => use.SyncAsync(me.Id(), ct));
        g.MapDelete("/", async (bool? borrarCarreras, ClaimsPrincipal me, StravaSync use, CancellationToken ct) =>
        {
            await use.DisconnectAsync(me.Id(), borrarCarreras == true, ct);
            return Results.NoContent();
        });

        // El navegador va a Strava desde el panel, que antes ha pedido la dirección con una petición protegida.
        g.MapPost(
            "/conectar",
            (HttpContext http, ClaimsPrincipal me, StravaSync use, IOptions<FitTrackOptions> options, IHostEnvironment environment) =>
            {
                var nonce = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
                var state = Protector(options).Protect($"{me.Id()}|{nonce}", StateLength);
                var url = use.AuthorizationUrl(state, new Uri($"{http.Request.Scheme}://{http.Request.Host}{Return}"));
                http.Response.Cookies.Append(StateCookie, nonce, Cookie(environment));
                return new { Url = url };
            }
        );
        g.MapGet("/vuelta", ReturnAsync);
    }

    /// <summary>
    /// Solo vale para el mismo usuario y el mismo navegador que lo empezaron: nadie puede vincular su Strava a la cuenta de otro.
    /// </summary>
    private static async Task<IResult> ReturnAsync(
        HttpContext http,
        string? code,
        string? scope,
        string? state,
        string? error,
        ClaimsPrincipal me,
        StravaSync use,
        IOptions<FitTrackOptions> options,
        IHostEnvironment environment,
        ILoggerFactory log,
        CancellationToken ct
    )
    {
        var nonce = http.Request.Cookies[StateCookie];
        http.Response.Cookies.Delete(StateCookie, Cookie(environment));
        if (error is not null)
            return Results.Redirect("/#/correr/strava-cancelado");
        try
        {
            if (code is null || state is null || nonce is null)
                return Results.Redirect("/#/correr/strava-error");
            if (Protector(options).Unprotect(state) != $"{me.Id()}|{nonce}")
                return Results.Redirect("/#/correr/strava-error");
            await use.ConnectAsync(me.Id(), code, (scope ?? "").Split([',', ' '], StringSplitOptions.RemoveEmptyEntries), ct);
            return Results.Redirect("/#/correr/strava-conectado");
        }
        catch (Exception ex) when (ex is DomainException or CryptographicException or FormatException)
        {
            log.CreateLogger(typeof(StravaEndpoints)).LogWarning(ex, "No se ha podido conectar con Strava.");
            var denied = ex is DomainException and not (StravaUnavailableException or StravaAuthorizationException);
            return Results.Redirect(denied ? "/#/correr/strava-sin-permiso" : "/#/correr/strava-error");
        }
    }

    private static ITimeLimitedDataProtector Protector(IOptions<FitTrackOptions> options) =>
        BrowserStateProtection.From(options.Value.MasterKey).CreateProtector("strava").ToTimeLimitedDataProtector();

    private static CookieOptions Cookie(IHostEnvironment environment) =>
        new()
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment(),
            Path = Return,
            MaxAge = StateLength,
        };
}
