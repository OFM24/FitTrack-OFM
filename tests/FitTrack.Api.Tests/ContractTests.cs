using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace FitTrack.Api.Tests;

[Collection(ApiCollection.Name)]
public class ContractTests(ApiFactory api)
{
    /// <summary>
    /// Si falla, la API ha cambiado y el panel no: ejecuta el test con ACTUALIZAR_CONTRATO=1 y después «npm run tipos-api» en web.
    /// </summary>
    [Fact]
    public async Task El_panel_conoce_el_contrato_actual()
    {
        var actual =
            JsonNode
                .Parse(await api.Anonymous().GetStringAsync("/contrato.json"))!
                .ToJsonString(new JsonSerializerOptions { WriteIndented = true })
                .ReplaceLineEndings("\n") + "\n";
        var file = Path.Combine(Path.GetDirectoryName(Here())!, "..", "..", "web", "openapi.json");
        if (Environment.GetEnvironmentVariable("ACTUALIZAR_CONTRATO") == "1")
            await File.WriteAllTextAsync(file, actual);
        Assert.Equal((await File.ReadAllTextAsync(file)).ReplaceLineEndings("\n"), actual);
    }

    private static string Here([CallerFilePath] string path = "") => path;
}
