using FitTrack.Domain.Common;
using FitTrack.Domain.Running;

namespace FitTrack.Tests;

public class RunningTests
{
    private static RunMetrics Metrics(int seconds = 3000, int? average = 150, int? max = 170, DateTime? at = null) =>
        new(at ?? Make.Now.AddHours(-2), Distance.FromKilometers(10), new Duration(seconds), 50, average, max);

    private static RunningActivity Imported() =>
        RunningActivity.ImportFromStrava(Make.Ana, "123", "Rodaje", RunType.Easy, Metrics(), Make.Now);

    [Fact]
    public void Una_carrera_comprueba_sus_datos()
    {
        void Log(RunMetrics m, params SplitData[] splits) =>
            RunningActivity.LogManual(Make.Ana, null, RunType.Easy, m, splits, null, Make.Now);
        Assert.Throws<DomainException>(() => Log(Metrics(average: 180, max: 170)));
        Assert.Throws<DomainException>(() => Log(Metrics(max: 300)));
        Assert.Throws<DomainException>(() => Log(Metrics(at: Make.Now.AddHours(1))));
        Assert.Throws<DomainException>(() => Log(Metrics() with { }, new SplitData(new Distance(11000), new Duration(3300))));
        Log(Metrics(average: null, max: null), new SplitData(new Distance(5000), new Duration(1500)));
    }

    [Fact]
    public void Lo_importado_se_corrige_en_Strava_pero_se_puede_clasificar_aqui()
    {
        var run = Imported();
        Assert.Equal("123", Assert.IsType<RunningActivityImportedFromStrava>(Assert.Single(run.PullEvents())).ExternalActivityId);
        Assert.Throws<DomainException>(() => run.Correct(Metrics(2000), [], Make.Now));
        run.Describe("Mi 10K", RunType.Race, "Con viento");

        Assert.False(run.Refresh(Metrics(), Make.Now)); // Nada nuevo: ni cambios ni eventos.
        Assert.Empty(run.PullEvents());
        Assert.True(run.Refresh(Metrics(2900), Make.Now));
        Assert.Equal((2900, "Mi 10K", RunType.Race), (run.Duration.Seconds, run.Title, run.Type));
    }

    [Fact]
    public void Borrar_una_importada_la_oculta_y_una_manual_la_elimina()
    {
        var run = Imported();
        Assert.False(run.Delete(Make.Now));
        Assert.NotNull(run.DiscardedAt);
        Assert.True(Make.Run(5, 1500).Delete(Make.Now));
    }

    [Fact]
    public void Cambiar_de_cuenta_de_Strava_empieza_la_sincronizacion_de_cero()
    {
        var connection = new StravaConnection(Make.Ana, 7, "a", "r", Make.Now.AddHours(6), Make.Now);
        connection.MarkSynced(Make.Now);
        connection.Reconnect(7, "a2", "r2", Make.Now);
        Assert.NotNull(connection.LastSyncAt);
        Assert.True(connection.NeedsRenewal(Make.Now));
        connection.Reconnect(8, "a3", "r3", Make.Now);
        Assert.Null(connection.LastSyncAt);
    }
}
