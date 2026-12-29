using System.Net;
using System.Net.Http.Json;
using static System.Net.HttpStatusCode;

namespace FitTrack.Api.Tests;

[Collection(ApiCollection.Name)]
public class AccessTests(ApiFactory api)
{
    [Fact]
    public async Task Entrar_por_el_SSO_enlaza_con_el_usuario_de_CORE_sin_copiar_sus_datos()
    {
        var id = Guid.NewGuid();
        var http = await api.AthleteAsync(id);
        Assert.Equal("Ana Núñez", (await http.ReadAsync("/sesion")).Text("name"));
        await api.AthleteAsync(id); // La segunda vez no crea otro perfil.
        Assert.Equal(1, await api.QueryAsync<long>($"SELECT COUNT(*) FROM athlete_profiles WHERE core_user_id = '{id}'"));
        Assert.Equal(0, await api.QueryAsync<long>("SELECT COUNT(*) FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name IN ('athlete_profiles', 'access_sessions') AND column_name REGEXP 'email|mail|password|user_name|display_name'"));
    }

    [Fact]
    public async Task Sin_el_permiso_de_la_aplicacion_no_se_entra()
    {
        var http = api.Anonymous();
        Assert.Equal("/#/acceso/sin-permiso", await api.EnterAsync(http, Guid.NewGuid()));
        Assert.Equal("/#/acceso/sin-permiso", await api.EnterAsync(http, Guid.NewGuid(), "s", "otro-rol"));
        Assert.Equal(Unauthorized, await http.GetAsync("/api/sesion").StatusAsync());
        Assert.Equal("/#/acceso/sin-permiso", (await http.GetAsync("/api/sso/vuelta?error=access_denied&state=x")).Headers.Location!.ToString());
        Assert.Equal("/#/acceso/error", (await http.GetAsync("/api/sso/vuelta?code=robado&state=inventado")).Headers.Location!.ToString());
    }

    [Fact]
    public async Task Los_cambios_exigen_sesion_y_cabecera_propia()
    {
        Assert.Equal(Unauthorized, await api.Anonymous().GetAsync("/api/ejercicios").StatusAsync());
        var http = await api.AthleteAsync();
        http.DefaultRequestHeaders.Remove("X-Requested-With");
        Assert.Equal(BadRequest, await http.PostAsJsonAsync("/api/sesiones", new { }).StatusAsync());
    }

    [Fact]
    public async Task Salir_y_el_cierre_en_el_SSO_cierran_la_sesion()
    {
        var http = await api.AthleteAsync();
        await http.DeleteAsync("/api/sesion").JsonAsync();
        Assert.Equal(Unauthorized, await http.GetAsync("/api/sesion").StatusAsync());

        var (first, second) = (api.Anonymous(), api.Anonymous());
        await api.EnterAsync(first, Guid.NewGuid(), "sesion-1", "atleta");
        await api.EnterAsync(second, Guid.NewGuid(), "sesion-2", "atleta");
        async Task<HttpStatusCode> Notify(string token) => await api.Anonymous().PostAsync("/api/sso/cierre", new FormUrlEncodedContent([new("logout_token", token)])).StatusAsync();
        Assert.Equal(BadRequest, await Notify("inventado"));
        Assert.Equal(BadRequest, await Notify(api.Sso.LogoutToken("sesion-1", audience: "otra-app")));
        Assert.Equal(BadRequest, await Notify(api.Sso.LogoutToken("sesion-1", withEvent: false)));
        Assert.Equal(OK, await first.GetAsync("/api/sesion").StatusAsync());
        Assert.Equal(OK, await Notify(api.Sso.LogoutToken("sesion-1")));
        Assert.Equal(Unauthorized, await first.GetAsync("/api/sesion").StatusAsync());
        Assert.Equal(OK, await second.GetAsync("/api/sesion").StatusAsync());
    }

    [Fact]
    public async Task El_perfil_guarda_preferencias_y_zonas()
    {
        var http = await api.AthleteAsync();
        await http.PutAsJsonAsync("/api/perfil", new { preferredUnit = "Lb", bodyWeight = new { value = 70.5, unit = "Kg" }, heartRateZones = new[] { 120, 140, 160, 175 } }).JsonAsync();
        var profile = await http.ReadAsync("/perfil");
        Assert.Equal(("Lb", 70.5m, 4), (profile.Text("preferredUnit"), profile["bodyWeight"]!.Number("value"), profile["heartRateZones"]!.AsArray().Count));
        await http.PutAsJsonAsync("/api/perfil", new { preferredUnit = "Kg" }).JsonAsync();
        Assert.Null((await http.ReadAsync("/perfil"))["bodyWeight"]);
        Assert.Equal(BadRequest, await http.PutAsJsonAsync("/api/perfil", new { preferredUnit = "Piedras" }).StatusAsync());
    }

    [Fact]
    public async Task Salud_y_cabeceras_de_seguridad()
    {
        var response = await api.Anonymous().GetAsync("/health");
        Assert.Equal(OK, response.StatusCode);
        Assert.Contains("default-src 'self'", response.Headers.GetValues("Content-Security-Policy").Single());
    }
}
