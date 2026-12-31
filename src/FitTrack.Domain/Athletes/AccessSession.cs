using FitTrack.Domain.Common;

namespace FitTrack.Domain.Athletes;

/// <summary>Sesión abierta tras entrar por el SSO. Del valor de la cookie solo se guarda el hash.</summary>
public class AccessSession
{
    private AccessSession() { }

    public AccessSession(string hash, CoreUserId userId, string? ssoSession, DateTime expiresAt) =>
        (Hash, UserId, SsoSession, ExpiresAt) = (hash, userId, ssoSession, expiresAt);

    public string Hash { get; private set; } = null!;
    public CoreUserId UserId { get; private set; } = null!;
    public string? SsoSession { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    public bool IsValidAt(DateTime nowUtc) => ExpiresAt > nowUtc;
}
