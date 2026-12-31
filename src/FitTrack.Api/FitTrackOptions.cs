using System.ComponentModel.DataAnnotations;

namespace FitTrack.Api;

public class FitTrackOptions
{
    /// <summary>32 bytes en base64. Cifra los tokens de Strava y el estado del acceso: nunca se guarda en la base de datos.</summary>
    [Required(AllowEmptyStrings = false, ErrorMessage = "Falta FitTrack:MasterKey (32 bytes en base64).")]
    public string MasterKey { get; set; } = "";
    public bool ApplyMigrations { get; set; } = true;

    /// <summary>Pasado este tiempo se vuelve a preguntar al SSO: quien haya perdido el acceso deja de entrar.</summary>
    [Range(5, 24 * 60)]
    public int SessionMinutes { get; set; } = 120;

    /// <summary>
    /// Dirección con la que se entra desde el navegador. Con ella se forman las URL de vuelta del SSO y de Strava, aunque un proxy intermedio no
    /// conserve el protocolo. Sin ella se usa la de cada petición.
    /// </summary>
    public Uri? PublicUrl { get; set; }
    public SsoOptions Sso { get; set; } = new();

    /// <summary>IP o redes (CIDR) de los proxies inversos cuyas cabeceras X-Forwarded-* se aceptan.</summary>
    public List<string> Proxies { get; set; } = [];
}

public class SsoOptions
{
    /// <summary>URL de SSO-OFM, la misma que anuncia como emisor.</summary>
    public string Authority { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";

    /// <summary>
    /// Autoridad que firma el certificado del SSO, si no es pública: el certificado en PEM o solo su base64, en una línea. Sustituye a las del sistema,
    /// solo para hablar con el SSO.
    /// </summary>
    public string CaCertificate { get; set; } = "";

    /// <summary>Rol de esta aplicación que debe tener el usuario en el SSO. Vacío: entra cualquiera al que el SSO deje pasar.</summary>
    public string RequiredRole { get; set; } = "atleta";

    public bool IsComplete => Uri.TryCreate(Authority, UriKind.Absolute, out _) && ClientId.Length > 0 && ClientSecret.Length > 0;
}
