using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;

namespace FitTrack.Application;

/// <summary>
/// Sesiones de acceso, abiertas tras entrar por el SSO. El valor de la cookie solo lo tiene el navegador: aquí se guarda su hash.
/// </summary>
public class Sessions(IAccessSessionRepository sessions, TimeProvider clock)
{
    /// <returns>El valor de la cookie. No se puede volver a obtener.</returns>
    public async Task<string> OpenAsync(CoreUserId user, string? ssoSession, TimeSpan length, CancellationToken ct = default)
    {
        var value = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var now = clock.Now();
        await sessions.RemoveExpiredAsync(now, ct);
        await sessions.AddAsync(new AccessSession(Hash(value), user, ssoSession, now + length), ct);
        return value;
    }

    /// <returns>De quién es, o null si no existe o ha caducado.</returns>
    public async Task<CoreUserId?> FindAsync(string value, CancellationToken ct = default) =>
        await sessions.FindAsync(Hash(value), ct) is { } session && session.IsValidAt(clock.Now()) ? session.UserId : null;

    public Task CloseAsync(string value, CancellationToken ct = default) => sessions.RemoveAsync(Hash(value), ct);

    /// <summary>Cierra las que se abrieron desde esa sesión del SSO o, si no se indica, todas las del usuario.</summary>
    public Task CloseFromSsoAsync(string? ssoSession, CoreUserId? user, CancellationToken ct = default) =>
        sessions.RemoveFromSsoAsync(ssoSession, user, ct);

    private static string Hash(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
