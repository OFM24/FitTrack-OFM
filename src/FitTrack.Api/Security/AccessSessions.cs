using System.Security.Claims;
using System.Text.Encodings.Web;
using FitTrack.Application;
using FitTrack.Domain.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Security;

/// <summary>
/// La sesión propia en el navegador: lee y escribe sus cookies. Abrirla, buscarla y cerrarla es de <see cref="Sessions"/>.
/// </summary>
public class AccessSessions(Sessions sessions, IOptions<FitTrackOptions> options, IHostEnvironment environment)
{
    public const string Scheme = "Session",
        Cookie = "fittrack",
        NameCookie = "fittrack-nombre";

    public async Task OpenAsync(HttpContext http, CoreUserId user, string? name, string? ssoSession)
    {
        var length = TimeSpan.FromMinutes(options.Value.SessionMinutes);
        var value = await sessions.OpenAsync(user, ssoSession, length, http.RequestAborted);
        http.Response.Cookies.Append(Cookie, value, CookieOptions(length));
        // El nombre solo se le muestra a su dueño. Va en su navegador para no copiar aquí los datos de CORE.
        http.Response.Cookies.Append(NameCookie, name ?? "", CookieOptions(length));
    }

    public async Task CloseAsync(HttpContext http)
    {
        if (http.Request.Cookies[Cookie] is { Length: > 0 } value)
            await sessions.CloseAsync(value, http.RequestAborted);
        http.Response.Cookies.Delete(Cookie, CookieOptions(null));
        http.Response.Cookies.Delete(NameCookie, CookieOptions(null));
    }

    // Lax, y no Strict: al volver de Strava el navegador debe enviarla. Los cambios exigen además una cabecera propia.
    private CookieOptions CookieOptions(TimeSpan? length) =>
        new()
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Lax,
            Secure = !environment.IsDevelopment(),
            Path = "/",
            MaxAge = length,
        };
}

public class SessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory log, UrlEncoder encoder, Sessions sessions)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, log, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Cookies[AccessSessions.Cookie] is not { Length: > 0 } value)
            return AuthenticateResult.NoResult();
        if (await sessions.FindAsync(value, Context.RequestAborted) is not { } user)
            return AuthenticateResult.Fail("Sesión caducada.");
        return AuthenticateResult.Success(
            new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], Scheme.Name)), Scheme.Name)
        );
    }
}

public static class PrincipalExtensions
{
    public static CoreUserId Id(this ClaimsPrincipal user) => CoreUserId.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier));
}
