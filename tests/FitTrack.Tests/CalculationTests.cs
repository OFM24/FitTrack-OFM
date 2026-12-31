using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Records;
using FitTrack.Domain.Running;
using FitTrack.Domain.Templates;
using FitTrack.Domain.Workouts;

namespace FitTrack.Tests;

public class CalculationTests
{
    [Theory]
    [InlineData(100, 1, 100)]
    [InlineData(100, 10, 133.33)]
    [InlineData(80, 5, 93.33)]
    public void La_repeticion_maxima_sigue_la_formula_de_Epley(double kg, int reps, double expected) =>
        Assert.Equal((decimal)expected, OneRepMaxEstimator.Estimate((decimal)kg, reps));

    [Fact]
    public void No_se_estima_con_muchas_repeticiones_ni_en_calentamiento()
    {
        Assert.Null(OneRepMaxEstimator.Estimate(60, 13));
        var session = Make.Session(Make.Exercise(), null, Make.Set(100, 5, SetType.Warmup), Make.Set(100, 5, SetType.Approach));
        Assert.All(session.Entries[0].Sets, s => Assert.Null(OneRepMaxEstimator.Estimate(s)));
    }

    [Fact]
    public void El_volumen_excluye_el_calentamiento_y_se_reparte_por_musculo()
    {
        var (press, row) = (Make.Exercise(), Make.Exercise(name: "Remo", muscle: MuscleGroup.Back));
        var session = Make.Session(press, null, Make.Set(40, 10, SetType.Warmup), Make.Set(80, 10), Make.Set(60, 10, SetType.DropSet));
        var entry = session.AddExercise(row);
        session.AddSet(entry.Id, new(SetType.Working, new Weight(100, WeightUnit.Lb), new Repetitions(10), null, null));
        Assert.Equal(1400 + 453.59237m, VolumeCalculator.Of(session));
        var muscles = VolumeCalculator.ByMuscle([session], new Dictionary<Guid, Exercise> { [press.Id] = press, [row.Id] = row });
        Assert.Equal((1400m, 453.59237m), (muscles[MuscleGroup.Chest], muscles[MuscleGroup.Back]));
    }

    [Fact]
    public void Los_records_salen_del_historial_en_orden_de_fecha()
    {
        var press = Make.Exercise();
        var first = Make.Completed(press, Make.Now.AddDays(-20), Make.Set(80, 5));
        var worse = Make.Completed(press, Make.Now.AddDays(-15), Make.Set(120, 5, SetType.Warmup), Make.Set(70, 5));
        var better = Make.Completed(press, Make.Now.AddDays(-10), Make.Set(85, 5));
        var open = Make.Session(press, Make.Now.AddHours(-1), Make.Set(200, 5));

        var weights = PersonalRecordDetector
            .ForExercise(press.Id, [better, open, worse, first])
            .Where(r => r.Kind == RecordKind.MaxWeight)
            .ToList();
        Assert.Equal([(80m, null, first.Id), (85m, 80m, better.Id)], weights.Select(r => (r.Value, r.Previous, r.SourceId)));

        // Anotar algo atrasado recoloca la progresión.
        var late = Make.Completed(press, Make.Now.AddDays(-30), Make.Set(82.5m, 5));
        weights = [.. PersonalRecordDetector.ForExercise(press.Id, [better, first, late]).Where(r => r.Kind == RecordKind.MaxWeight)];
        Assert.Equal([82.5m, 85m], weights.Select(r => r.Value));
    }

    [Fact]
    public void Cada_ejercicio_tiene_los_records_que_le_corresponden()
    {
        RecordKind[] Kinds(LoadType load, SetData set)
        {
            var exercise = Make.Exercise(load);
            return
            [
                .. PersonalRecordDetector
                    .ForExercise(exercise.Id, [Make.Completed(exercise, Make.Now.AddDays(-1), set)])
                    .Select(r => r.Kind),
            ];
        }
        Assert.Equal(
            [RecordKind.MaxWeight, RecordKind.EstimatedOneRepMax, RecordKind.BestSetVolume],
            Kinds(LoadType.Barbell, Make.Set(80, 5))
        );
        Assert.Equal([RecordKind.MostReps], Kinds(LoadType.Bodyweight, Make.Set(null, 12)));
        Assert.Equal([RecordKind.LongestHold], Kinds(LoadType.Time, Make.Hold(60)));
    }

    [Fact]
    public void Solo_superar_una_marca_anterior_anuncia_un_record()
    {
        var mark = new RecordMark(RecordKind.MaxWeight, Guid.NewGuid(), 80, null, Make.Now, Guid.NewGuid());
        Assert.Empty(new PersonalRecord(Make.Ana, mark).PullEvents());
        var broken = Assert.IsType<PersonalRecordBroken>(
            Assert.Single(new PersonalRecord(Make.Ana, mark with { Value = 85, Previous = 80 }).PullEvents())
        );
        Assert.Equal((85m, 80m), (broken.Value, broken.Previous));
    }

    [Fact]
    public void Las_mejores_marcas_de_running_buscan_el_tramo_mas_rapido()
    {
        Assert.Null(BestEffort.Seconds(Make.Run(4.9m, 1500), 5000));
        Assert.Equal(1500, BestEffort.Seconds(Make.Run(10, 3000), 5000)); // Sin parciales, a ritmo medio.

        int[] seconds = [330, 320, 280, 270, 330, 330];
        var splits = seconds.Select(s => new SplitData(new Distance(1000), new Duration(s))).ToArray();
        Assert.Equal(270, BestEffort.Seconds(Make.Run(6, seconds.Sum(), null, splits), 1000));
        Assert.Equal(1530, BestEffort.Seconds(Make.Run(6, seconds.Sum(), null, splits), 5000)); // 320 + 280 + 270 + 330 + 330
        // Parciales que solo cubren la mitad no se usan.
        Assert.Equal(300, BestEffort.Seconds(Make.Run(10, 3000, null, splits[..5]), 1000));

        var records = PersonalRecordDetector.ForRunning([
            Make.Run(10, 3000, Make.Now.AddDays(-5)),
            Make.Run(21.1m, 6330, Make.Now.AddDays(-3)),
            Make.Run(10, 2800, Make.Now.AddDays(-1)),
        ]);
        Assert.Equal([3000m, 2800m], records.Where(r => r.Kind == RecordKind.Fastest10K).Select(r => r.Value));
        Assert.Equal(6330, Assert.Single(records, r => r.Kind == RecordKind.FastestHalfMarathon).Value);
    }

    [Theory]
    [InlineData(80, 12, 2, OverloadAdvice.IncreaseWeight, 82.5, 8)] // Arriba del rango y con margen.
    [InlineData(80, 12, null, OverloadAdvice.IncreaseWeight, 82.5, 8)] // Sin esfuerzo anotado, bastan las repeticiones.
    [InlineData(80, 12, 0, OverloadAdvice.Repeat, 80, 12)] // Arriba, pero al límite.
    [InlineData(80, 10, 2, OverloadAdvice.AddReps, 80, 11)]
    [InlineData(80, 10, 0, OverloadAdvice.Repeat, 80, 10)]
    [InlineData(80, 9, 4, OverloadAdvice.IncreaseWeight, 82.5, 9)] // Demasiado fácil.
    [InlineData(80, 6, 0, OverloadAdvice.ReduceWeight, 75, 8)]
    [InlineData(80, 6, 2, OverloadAdvice.AddReps, 80, 7)]
    [InlineData(2.5, 6, 0, OverloadAdvice.Repeat, 2.5, 8)] // No hay menos peso.
    public void La_sobrecarga_progresiva_depende_de_las_repeticiones_y_del_margen(
        double kg,
        int reps,
        int? rir,
        OverloadAdvice advice,
        double nextKg,
        int nextReps
    )
    {
        var press = Make.Exercise();
        var session = Make.Session(
            press,
            null,
            Make.Set(20, 15, SetType.Warmup),
            Make.Set((decimal)kg, reps, rir: rir),
            Make.Set((decimal)kg, reps + 1, rir: rir)
        );
        var next = ProgressiveOverload.Suggest(session.Entries[0], press, new RepRange(8, 12))!;
        Assert.Equal((advice, (decimal)nextKg, nextReps), (next.Advice, next.Weight!.Value, next.Reps));
    }

    [Fact]
    public void El_salto_de_peso_depende_del_ejercicio_y_de_la_unidad()
    {
        decimal Next(Exercise exercise, Weight? weight) =>
            ProgressiveOverload
                .Suggest(
                    Make.Session(exercise, null, new SetData(SetType.Working, weight, new Repetitions(12), null, null)).Entries[0],
                    exercise
                )!
                .Weight!.Value;
        Assert.Equal(105, Next(Make.Exercise(pattern: MovementPattern.Squat), new(100, WeightUnit.Kg)));
        Assert.Equal(230, Next(Make.Exercise(pattern: MovementPattern.Hinge), new(220, WeightUnit.Lb)));
        Assert.Equal(22, Next(Make.Exercise(LoadType.Dumbbell), new(20, WeightUnit.Kg)));
        Assert.Equal(2.5m, Next(Make.Exercise(LoadType.Bodyweight), null)); // Empieza el lastre.
    }

    [Fact]
    public void Por_tiempo_se_propone_aguantar_mas_y_sin_series_nada()
    {
        var plank = Make.Exercise(LoadType.Time);
        Assert.Equal((OverloadAdvice.AddTime, 66), Suggest(Make.Hold(60, 2)));
        Assert.Equal((OverloadAdvice.Repeat, 60), Suggest(Make.Hold(60, 0)));
        Assert.Null(ProgressiveOverload.Suggest(Make.Session(plank).Entries[0], plank));

        (OverloadAdvice, int?) Suggest(SetData set)
        {
            var s = ProgressiveOverload.Suggest(Make.Session(plank, null, set).Entries[0], plank)!;
            return (s.Advice, s.HoldSeconds);
        }
    }
}
