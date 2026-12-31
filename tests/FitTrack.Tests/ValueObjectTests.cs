using FitTrack.Domain.Athletes;
using FitTrack.Domain.Common;

namespace FitTrack.Tests;

public class ValueObjectTests
{
    [Fact]
    public void El_peso_se_convierte_entre_unidades()
    {
        Assert.Equal(45.36m, new Weight(100, WeightUnit.Lb).In(WeightUnit.Kg).Value);
        Assert.Equal(220.46m, new Weight(100, WeightUnit.Kg).In(WeightUnit.Lb).Value);
        Assert.Equal(45.359237m, new Weight(100, WeightUnit.Lb).Kilograms);
        for (var kg = 0.5m; kg < 300; kg += 0.5m)
            Assert.Equal(kg, Math.Round(new Weight(kg, WeightUnit.Kg).In(WeightUnit.Lb).In(WeightUnit.Kg).Value * 20) / 20); // Ir y volver no lo cambia.
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(2000.01)]
    public void El_peso_tiene_limites(double value) => Assert.Throws<DomainException>(() => new Weight((decimal)value, WeightUnit.Kg));

    [Fact]
    public void Un_peso_cero_es_valido() => Assert.Equal(0, new Weight(0, WeightUnit.Lb).Kilograms);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Repeticiones_distancia_y_duracion_son_positivas(int value)
    {
        Assert.Throws<DomainException>(() => new Repetitions(value));
        Assert.Throws<DomainException>(() => new Distance(value));
        Assert.Throws<DomainException>(() => new Duration(value));
    }

    [Theory]
    [InlineData(EffortScale.Rpe, 1, true)]
    [InlineData(EffortScale.Rpe, 8.5, true)]
    [InlineData(EffortScale.Rpe, 10, true)]
    [InlineData(EffortScale.Rpe, 0.5, false)]
    [InlineData(EffortScale.Rpe, 10.5, false)]
    [InlineData(EffortScale.Rpe, 8.3, false)]
    [InlineData(EffortScale.Rir, 0, true)]
    [InlineData(EffortScale.Rir, 5, true)]
    [InlineData(EffortScale.Rir, 6, false)]
    [InlineData(EffortScale.Rir, 1.5, false)]
    public void El_esfuerzo_respeta_su_escala(EffortScale scale, double value, bool valid)
    {
        var error = Record.Exception(() => new Rpe((decimal)value, scale));
        Assert.Equal(valid, error is null);
    }

    [Fact]
    public void RPE_8_equivale_a_dos_en_reserva() => Assert.Equal(new Rpe(2, EffortScale.Rir).InReserve, new Rpe(8).InReserve);

    [Fact]
    public void El_ritmo_sale_de_la_distancia_y_la_duracion()
    {
        Assert.Equal("5:00 /km", new Pace(Distance.FromKilometers(10), new Duration(3000)).ToString());
        Assert.Equal("5:00 /km", new Pace(new Distance(1001), new Duration(300)).ToString()); // 299,7 s no es 4:60.
    }

    [Fact]
    public void Un_intervalo_no_puede_acabar_antes_de_empezar()
    {
        var now = DateTime.UtcNow;
        Assert.Throws<DomainException>(() => new DateRange(now, now.AddSeconds(-1)));
        var range = new DateRange(now, now.AddDays(1));
        Assert.True(range.Contains(now) && !range.Contains(now.AddDays(1)));
    }

    [Fact]
    public void Hace_falta_un_usuario_de_CORE()
    {
        Assert.Throws<DomainException>(() => new CoreUserId(Guid.Empty));
        Assert.Throws<DomainException>(() => CoreUserId.Parse("admin"));
    }

    [Fact]
    public void Las_zonas_clasifican_pulsaciones_y_ritmos()
    {
        var hr = new HeartRateZones([120, 140, 160, 175]);
        Assert.Equal([1, 2, 5], new[] { 119, 120, 180 }.Select(hr.ZoneOf));
        var pace = new PaceZones([360, 330, 300, 270]);
        Assert.Equal(1, pace.ZoneOf(new(new Distance(1000), new Duration(400))));
        Assert.Equal(4, pace.ZoneOf(new(new Distance(1000), new Duration(300))));
        Assert.Throws<DomainException>(() => new HeartRateZones([140, 120, 160, 175]));
        Assert.Throws<DomainException>(() => new PaceZones([270, 300, 330, 360]));
    }
}
