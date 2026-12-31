using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Web;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FitTrack.Api.Tests;

/// <summary>SSO-OFM en memoria: comprueba el secreto y PKCE, y firma tokens con los mismos claims.</summary>
public sealed class FakeSso : HttpMessageHandler
{
    public const string Url = "https://sso.test/";
    private readonly RsaSecurityKey _key = new(RSA.Create(2048)) { KeyId = "k1" };
    public (Guid Id, string Name, string[] Roles, string Session) Person;
    public string? Nonce,
        Challenge;

    /// <summary>Para los ataques: fabrica otro token de identidad con esos mismos claims.</summary>
    public Func<Dictionary<string, object>, string>? Forge;
    public RsaSecurityKey Key => _key;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path.EndsWith("openid-configuration"))
            return Json(
                new
                {
                    issuer = Url,
                    authorization_endpoint = Url + "connect/authorize",
                    token_endpoint = Url + "connect/token",
                    jwks_uri = Url + "jwks",
                }
            );
        if (path == "/jwks")
        {
            var p = _key.Rsa.ExportParameters(false);
            return Json(
                new
                {
                    keys = new[]
                    {
                        new
                        {
                            kty = "RSA",
                            kid = "k1",
                            use = "sig",
                            alg = "RS256",
                            n = Base64UrlEncoder.Encode(p.Modulus),
                            e = Base64UrlEncoder.Encode(p.Exponent),
                        },
                    },
                }
            );
        }
        var form = HttpUtility.ParseQueryString(await request.Content!.ReadAsStringAsync(ct));
        Assert.Equal(("codigo", "secreto-sso"), (form["code"], form["client_secret"]));
        Assert.Equal(Challenge, Base64UrlEncoder.Encode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]!))));
        var claims = new Dictionary<string, object>
        {
            ["sub"] = Person.Id.ToString(),
            ["name"] = Person.Name,
            ["nonce"] = Nonce!,
            ["sid"] = Person.Session,
            ["roles_aplicacion"] = Person.Roles,
        };
        return Json(
            new
            {
                access_token = "x",
                token_type = "Bearer",
                id_token = Forge?.Invoke(claims) ?? Sign(claims),
            }
        );
    }

    public string LogoutToken(string session, string audience = "fittrack", bool withEvent = true, string? type = "logout+jwt")
    {
        var claims = new Dictionary<string, object> { ["sid"] = session };
        if (withEvent)
            claims["events"] = new Dictionary<string, object>
            {
                ["http://schemas.openid.net/event/backchannel-logout"] = new Dictionary<string, object>(),
            };
        return Sign(claims, audience, type);
    }

    private string Sign(Dictionary<string, object> claims, string audience = "fittrack", string? type = null) =>
        new JsonWebTokenHandler().CreateToken(
            new SecurityTokenDescriptor
            {
                Issuer = Url,
                Audience = audience,
                TokenType = type,
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new(_key, SecurityAlgorithms.RsaSha256),
                Claims = claims,
            }
        );

    private static HttpResponseMessage Json(object value) =>
        new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
}
