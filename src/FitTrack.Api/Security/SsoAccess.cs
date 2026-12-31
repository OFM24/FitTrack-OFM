using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.RegularExpressions;
using FitTrack.Api.Adapters;
using FitTrack.Application;
using FitTrack.Domain.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace FitTrack.Api.Security;

/// <summary>Única entrada a la aplicación: OpenID Connect con SSO-OFM. El <c>sub</c> del token es el GUID del usuario en CORE.</summary>
public static class SsoAccess
{
    public const string Scheme = "Sso";
    private const string RolesClaim = "roles_aplicacion";
    private const string LogoutEvent = "http://schemas.openid.net/event/backchannel-logout";

    public static void AddSso(this AuthenticationBuilder authentication, FitTrackOptions options, bool development) =>
        authentication.AddOpenIdConnect(Scheme, o =>
        {
            o.Authority = options.Sso.Authority;
            o.ClientId = options.Sso.ClientId;
            o.ClientSecret = options.Sso.ClientSecret;
            o.RequireHttpsMetadata = !development;
            o.CallbackPath = "/api/sso/vuelta";
            o.SignInScheme = AccessSessions.Scheme; // No llega a usarse: la sesión se abre en OnTicketReceived.
            o.ResponseType = OpenIdConnectResponseType.Code;
            o.ResponseMode = OpenIdConnectResponseMode.Query; // Así bastan cookies SameSite=Lax.
            o.MapInboundClaims = false;
            o.Scope.Clear();
            foreach (var scope in new[] { "openid", "profile", "roles" })
                o.Scope.Add(scope);
            if (options.Sso.CaCertificate.Length > 0)
                o.BackchannelHttpHandler = Trusting(options.Sso.CaCertificate);
            o.DataProtectionProvider = BrowserStateProtection.From(options.MasterKey);
            foreach (var cookie in new[] { o.CorrelationCookie, o.NonceCookie })
            {
                cookie.SameSite = SameSiteMode.Lax;
                cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            }
            // ASP.NET no exige firma en el token que llega directo del SSO: se fía del TLS. Aquí se comprueba siempre.
            o.Events.OnTokenResponseReceived = async context =>
            {
                if (
                    !(
                        await ValidateRefreshingAsync(
                            context.TokenEndpointResponse.IdToken,
                            context.Options,
                            context.HttpContext.RequestAborted
                        )
                    ).IsValid
                )
                    context.Fail("El token de identidad no es válido.");
            };
            o.Events.OnTicketReceived = ReceiveAsync;
            o.Events.OnRemoteFailure = context =>
            {
                Log(context.HttpContext).LogWarning(context.Failure, "Ha fallado el acceso con el SSO.");
                // El SSO contesta access_denied a quien no tiene asignada la aplicación.
                var denied =
                    context.Failure?.Data["error"] as string == "access_denied" || context.Request.Query["error"] == "access_denied";
                context.Response.Redirect(denied ? "/#/acceso/sin-permiso" : "/#/acceso/error");
                context.HandleResponse();
                return Task.CompletedTask;
            };
        });

    /// <summary>Solo acepta certificados firmados por esa autoridad, y sigue comprobando el nombre del servidor y la caducidad.</summary>
    public static SocketsHttpHandler Trusting(string certificate)
    {
        X509Certificate2 authority;
        try
        {
            authority = X509CertificateLoader.LoadCertificate(
                Convert.FromBase64String(Regex.Replace(certificate, "-----[A-Z ]+-----|\\s", ""))
            );
        }
        catch (Exception ex) when (ex is FormatException or CryptographicException)
        {
            throw new InvalidOperationException("FitTrack:Sso:CaCertificate no es un certificado válido.", ex);
        }
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck }; // Una autoridad propia no suele publicar revocaciones.
        policy.CustomTrustStore.Add(authority);
        return new SocketsHttpHandler { SslOptions = { CertificateChainPolicy = policy } };
    }

    public static void MapSso(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/sso/entrar", async (HttpContext http) =>
        {
            try
            {
                await http.ChallengeAsync(Scheme, new AuthenticationProperties { RedirectUri = "/" });
            }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or IOException && !http.Response.HasStarted)
            {
                Log(http).LogWarning(ex, "El SSO no responde.");
                http.Response.Redirect("/#/acceso/error");
            }
        });
        app.MapPost("/api/sso/cierre", BackChannelLogoutAsync).DisableAntiforgery();
    }

    private static async Task ReceiveAsync(TicketReceivedContext context)
    {
        context.HandleResponse();
        var http = context.HttpContext;
        var person = context.Principal!;
        var role = http.RequestServices.GetRequiredService<IOptions<FitTrackOptions>>().Value.Sso.RequiredRole;
        if (role.Length > 0 && !person.HasClaim(RolesClaim, role))
        {
            http.Response.Redirect("/#/acceso/sin-permiso");
            return;
        }
        try
        {
            var user = CoreUserId.Parse(person.FindFirstValue("sub"));
            await http.RequestServices.GetRequiredService<AthleteProfiles>().EnsureAsync(user, http.RequestAborted);
            await http
                .RequestServices.GetRequiredService<AccessSessions>()
                .OpenAsync(http, user, person.FindFirstValue("name"), person.FindFirstValue("sid"));
            http.Response.Redirect("/");
        }
        catch (DomainException ex)
        {
            Log(http).LogWarning(ex, "El SSO ha enviado un usuario que no se puede usar.");
            http.Response.Redirect("/#/acceso/error");
        }
    }

    /// <summary>Al cerrar la sesión en el SSO se cierra también aquí (OpenID Connect Back-Channel Logout).</summary>
    private static async Task<IResult> BackChannelLogoutAsync(
        HttpContext http,
        IOptionsMonitor<OpenIdConnectOptions> options,
        Sessions sessions,
        CancellationToken ct
    )
    {
        if (
            !http.Request.HasFormContentType
            || (await http.Request.ReadFormAsync(ct))["logout_token"].ToString() is not { Length: > 0 } token
        )
            return Results.BadRequest();
        var sso = options.Get(Scheme);
        var result = await ValidateRefreshingAsync(token, sso, ct);
        // Lleva la misma firma que un token de identidad: lo distinguen el evento y no tener nonce.
        if (
            !result.IsValid
            || result.SecurityToken is not JsonWebToken jwt
            || jwt.TryGetPayloadValue<string>("nonce", out _)
            || !jwt.TryGetPayloadValue<JsonElement>("events", out var events)
            || events.ValueKind != JsonValueKind.Object
            || !events.TryGetProperty(LogoutEvent, out _)
        )
            return Results.BadRequest();
        var session = jwt.TryGetPayloadValue<string>("sid", out var sid) ? sid : null;
        var user = Guid.TryParse(jwt.Subject, out var id) ? new CoreUserId(id) : null;
        if (session is null && user is null)
            return Results.BadRequest();
        await sessions.CloseFromSsoAsync(session, user, ct);
        return Results.Ok();
    }

    private static async Task<TokenValidationResult> ValidateRefreshingAsync(string token, OpenIdConnectOptions sso, CancellationToken ct)
    {
        var result = await ValidateAsync(token, sso, ct);
        if (result.IsValid || result.Exception is not SecurityTokenSignatureKeyNotFoundException)
            return result;
        sso.ConfigurationManager!.RequestRefresh(); // El SSO puede haber cambiado de clave.
        return await ValidateAsync(token, sso, ct);
    }

    private static async Task<TokenValidationResult> ValidateAsync(string token, OpenIdConnectOptions sso, CancellationToken ct)
    {
        var configuration = await sso.ConfigurationManager!.GetConfigurationAsync(ct);
        return await new JsonWebTokenHandler().ValidateTokenAsync(
            token,
            new TokenValidationParameters
            {
                ValidIssuer = configuration.Issuer,
                ValidAudience = sso.ClientId,
                IssuerSigningKeys = configuration.SigningKeys,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256, SecurityAlgorithms.RsaSsaPssSha256, SecurityAlgorithms.EcdsaSha256],
            }
        );
    }

    private static ILogger Log(HttpContext http) =>
        http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SsoAccess));
}
