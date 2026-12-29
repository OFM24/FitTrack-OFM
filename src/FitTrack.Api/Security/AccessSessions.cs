using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Security;

/// <summary>Sesión propia, abierta tras entrar por el SSO. En la base de datos solo está el hash de la cookie y el GUID de CORE.</summary>
public class AccessSessions(IAccessSessionRepository sessions, IOptions<FitTrackOptions> options, IHostEnvironment environment, TimeProvider clock)
{
    public const string Scheme = "Session", Cookie = "fittrack", NameCookie = "fittrack-nombre";

    public async Task OpenAsync(HttpContext http, CoreUserId user, string? name, string? ssoSession)
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var length = TimeSpan.FromMinutes(options.Value.SessionMinutes);
        var now = clock.GetUtcNow().UtcDateTime;
        await sessions.RemoveExpiredAsync(now, http.RequestAborted);
        await sessions.AddAsync(new AccessSession(Hash(value), user, ssoSession, now + length), http.RequestAborted);
        http.Response.Cookies.Append(Cookie, value, CookieOptions(length));
        // El nombre solo se le muestra a su dueño. Va en su navegador para no copiar aquí los datos de CORE.
        http.Response.Cookies.Append(NameCookie, name ?? "", CookieOptions(length));
    }

    public async Task CloseAsync(HttpContext http)
    {
        if (http.Request.Cookies[Cookie] is { Length: > 0 } value) await sessions.RemoveAsync(Hash(value), http.RequestAborted);
        http.Response.Cookies.Delete(Cookie, CookieOptions(null));
        http.Response.Cookies.Delete(NameCookie, CookieOptions(null));
    }

    public async Task<CoreUserId?> FindAsync(string value, CancellationToken ct) =>
        await sessions.FindAsync(Hash(value), ct) is { } session && session.ExpiresAt > clock.GetUtcNow().UtcDateTime ? session.UserId : null;

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    // Lax, y no Strict: al volver de Strava el navegador debe enviarla. Los cambios exigen además una cabecera propia.
    private CookieOptions CookieOptions(TimeSpan? length) => new() { HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = !environment.IsDevelopment(), Path = "/", MaxAge = length };
}

public class SessionHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory log, UrlEncoder encoder, AccessSessions sessions) : AuthenticationHandler<AuthenticationSchemeOptions>(options, log, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Request.Cookies[AccessSessions.Cookie] is not { Length: > 0 } value) return AuthenticateResult.NoResult();
        if (await sessions.FindAsync(value, Context.RequestAborted) is not { } user) return AuthenticateResult.Fail("Sesión caducada.");
        return AuthenticateResult.Success(new(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString())], Scheme.Name)), Scheme.Name));
    }
}

public static class PrincipalExtensions
{
    public static CoreUserId Id(this ClaimsPrincipal user) => CoreUserId.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier));
}
