using System.Security.Cryptography;
using System.Text;
using FitTrack.Application.Ports;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Adapters;

/// <summary>AES-256-GCM: nonce aleatorio, etiqueta y texto cifrado, en ese orden.</summary>
internal static class Sealed
{
    private const int Nonce = 12,
        Tag = 16;

    public static byte[] Close(byte[] key, byte[] plain, byte[]? context = null)
    {
        var data = new byte[Nonce + Tag + plain.Length];
        RandomNumberGenerator.Fill(data.AsSpan(0, Nonce));
        using var aes = new AesGcm(key, Tag);
        aes.Encrypt(data.AsSpan(0, Nonce), plain, data.AsSpan(Nonce + Tag), data.AsSpan(Nonce, Tag), context);
        return data;
    }

    public static byte[] Open(byte[] key, byte[] data, byte[]? context = null)
    {
        if (data.Length < Nonce + Tag)
            throw new CryptographicException("Dato cifrado incompleto.");
        var plain = new byte[data.Length - Nonce - Tag];
        using var aes = new AesGcm(key, Tag);
        aes.Decrypt(data.AsSpan(0, Nonce), data.AsSpan(Nonce + Tag), data.AsSpan(Nonce, Tag), plain, context);
        return plain;
    }

    /// <summary>Una clave distinta para cada uso, a partir de la maestra.</summary>
    public static byte[] Derive(string masterKey, string purpose)
    {
        var bytes = new byte[33];
        if (!Convert.TryFromBase64String(masterKey, bytes, out var length) || length != 32)
            throw new InvalidOperationException("FitTrack:MasterKey debe ser 32 bytes en base64. Genera una con: openssl rand -base64 32");
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, bytes[..32], 32, info: Encoding.UTF8.GetBytes(purpose));
    }
}

public class SecretProtector(IOptions<FitTrackOptions> options) : ISecretProtector
{
    private readonly byte[] _key = Sealed.Derive(options.Value.MasterKey, "fittrack-secretos-v1");

    public string Protect(string plain, string context) =>
        Convert.ToBase64String(Sealed.Close(_key, Encoding.UTF8.GetBytes(plain), Encoding.UTF8.GetBytes(context)));

    public string Unprotect(string cipher, string context) =>
        Encoding.UTF8.GetString(Sealed.Open(_key, Convert.FromBase64String(cipher), Encoding.UTF8.GetBytes(context)));
}

/// <summary>
/// Protege el estado que viaja por el navegador al ir al SSO o a Strava. Sale de la clave maestra, así que vale entre instancias
/// y durante un despliegue sin compartir nada más.
/// </summary>
public class BrowserStateProtection(byte[] key) : IDataProtectionProvider, IDataProtector
{
    public static BrowserStateProtection From(string masterKey) => new(Sealed.Derive(masterKey, "fittrack-navegador-v1"));

    public IDataProtector CreateProtector(string purpose) =>
        new BrowserStateProtection(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(purpose)));

    public byte[] Protect(byte[] plaintext) => Sealed.Close(key, plaintext);

    public byte[] Unprotect(byte[] protectedData) => Sealed.Open(key, protectedData);
}
