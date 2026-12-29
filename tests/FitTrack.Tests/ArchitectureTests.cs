using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Artifact.FitTrack.MySql.Context;
using FitTrack.Application;
using FitTrack.Domain.Common;
using FitTrack.Domain.Workouts;
using FitTrack.Strava;

namespace FitTrack.Tests;

public class ArchitectureTests
{
    private static readonly Assembly Domain = typeof(WorkoutSession).Assembly;

    [Fact]
    public void El_dominio_no_depende_de_nada()
    {
        Assert.All(Domain.GetReferencedAssemblies(), a => Assert.StartsWith("System.", a.Name));
        Assert.Empty(References("FitTrack.Domain")); // Una referencia sin usar no aparece en el ensamblado.
    }

    [Fact]
    public void Los_casos_de_uso_solo_dependen_del_dominio_y_de_abstracciones()
    {
        string[] allowed = ["FitTrack.Domain", "Microsoft.Extensions.DependencyInjection.Abstractions", "Microsoft.Extensions.Logging.Abstractions"];
        Assert.All(typeof(WorkoutTracking).Assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(n => !n.StartsWith("System.")), n => Assert.Contains(n, allowed));
        Assert.All(References("FitTrack.Application"), r => Assert.Contains(r, allowed));
    }

    [Fact]
    public void Los_adaptadores_no_se_conocen_entre_si()
    {
        Assert.Equal(["FitTrack.Domain"], Own(typeof(FitTrackDbContext).Assembly));
        Assert.Equal(["FitTrack.Application", "FitTrack.Domain"], Own(typeof(StravaClient).Assembly));

        static string[] Own(Assembly a) => [.. a.GetReferencedAssemblies().Select(r => r.Name!).Where(n => n.Contains("FitTrack")).Order()];
    }

    [Fact]
    public void El_estado_del_dominio_no_se_puede_cambiar_desde_fuera()
    {
        var open = Domain.GetExportedTypes().SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(p => p.SetMethod is { IsPublic: true } set && !set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit))).Select(p => $"{p.DeclaringType!.Name}.{p.Name}");
        Assert.Empty(open);
        Assert.All(Domain.GetExportedTypes().Where(t => t.IsSubclassOf(typeof(AggregateRoot))), t => Assert.DoesNotContain(t.GetConstructors(), c => c.GetParameters().Length == 0));
    }

    private static IEnumerable<string> References(string project, [CallerFilePath] string path = "") =>
        XDocument.Load(Path.Combine(Path.GetDirectoryName(path)!, "..", "..", "src", project, project + ".csproj")).Descendants()
            .Where(e => e.Name.LocalName is "PackageReference" or "ProjectReference" or "FrameworkReference")
            .Select(e => Path.GetFileNameWithoutExtension(e.Attribute("Include")!.Value.Replace('\\', '/') + (e.Name.LocalName == "ProjectReference" ? "" : ".x")));
}
