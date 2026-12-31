using System.Security.Claims;
using FitTrack.Api.Adapters;
using FitTrack.Application;
using FitTrack.Domain.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using Sso.Cliente;

namespace FitTrack.Api.Security;

/// <summary>
/// Única entrada a la aplicación: el SSO. El protocolo y la validación de sus tokens son de <c>Sso.Cliente</c>, común a todas las aplicaciones. Aquí
/// se decide quién pasa y se abre su sesión.
/// </summary>
public static class SsoAccess
{
    public static void AddSso(this AuthenticationBuilder authentication, FitTrackOptions options, bool development) =>
        authentication.AddAccesoSso(
            new()
            {
                Authority = options.Sso.Authority,
                ClientId = options.Sso.ClientId,
                ClientSecret = options.Sso.ClientSecret,
                CertificadoAutoridad = options.Sso.CaCertificate,
                Proteccion = BrowserStateProtection.From(options.MasterKey),
                EsquemaSesion = AccessSessions.Scheme,
                AlEntrar = EnterAsync,
                Desarrollo = development,
            }
        );

    public static void MapSso(this IEndpointRouteBuilder app)
    {
        app.MapEntradaSso().WithTags(nameof(SsoAccess));
        app.MapCierreSso(CloseAsync).WithTags(nameof(SsoAccess));
    }

    private static Task CloseAsync(HttpContext http, CierreSso closed) =>
        http
            .RequestServices.GetRequiredService<Sessions>()
            .CloseFromSsoAsync(closed.Sesion, closed.Usuario is { } user ? new CoreUserId(user) : null, http.RequestAborted);

    private static async Task<string> EnterAsync(TicketReceivedContext context)
    {
        var http = context.HttpContext;
        var person = context.Principal!;
        var role = http.RequestServices.GetRequiredService<IOptions<FitTrackOptions>>().Value.Sso.RequiredRole;
        if (role.Length > 0 && !person.HasClaim(AccesoSso.ClaimRoles, role))
            return AccesoSso.RutaSinPermiso;
        try
        {
            var user = CoreUserId.Parse(person.FindFirstValue("sub"));
            await http.RequestServices.GetRequiredService<AthleteProfiles>().EnsureAsync(user, http.RequestAborted);
            await http
                .RequestServices.GetRequiredService<AccessSessions>()
                .OpenAsync(http, user, person.FindFirstValue("name"), person.FindFirstValue("sid"));
            return "/";
        }
        catch (DomainException ex)
        {
            http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(SsoAccess))
                .LogWarning(ex, "El SSO ha enviado un usuario que no se puede usar.");
            return AccesoSso.RutaError;
        }
    }
}
