using FitTrack.Domain.Common;
using FitTrack.Domain.Exercises;
using FitTrack.Domain.Templates;

namespace FitTrack.Domain.Workouts;

public enum OverloadAdvice
{
    IncreaseWeight,
    AddReps,
    AddTime,
    Repeat,
    ReduceWeight,
}

public sealed record OverloadSuggestion(OverloadAdvice Advice, Weight? Weight, int? Reps, int? HoldSeconds, string Reason);

/// <summary>
/// Doble progresión: primero más repeticiones dentro del rango y, al llegar arriba con margen, más peso.
/// El esfuerzo anotado (RPE o RIR) decide si hay margen.
/// </summary>
public static class ProgressiveOverload
{
    public static readonly RepRange DefaultRange = new(8, 12);

    /// <param name="last">El ejercicio en la última sesión completada.</param>
    /// <returns>Null si no hay series efectivas de las que partir.</returns>
    public static OverloadSuggestion? Suggest(ExerciseEntry last, Exercise exercise, RepRange? range = null)
    {
        SetEntry[] sets = [.. last.Sets.Where(s => s.Type is SetType.Working or SetType.Failure)];
        if (sets.Length == 0)
            return null;
        // La serie más dura manda. Llegar al fallo es no dejar nada en reserva.
        var reserve = sets.Select(s => s.Type == SetType.Failure ? 0 : s.Effort?.InReserve).Min();
        if (exercise.LoadType == LoadType.Time)
            return ForTime(sets, reserve);

        range ??= last.Target?.Reps ?? DefaultRange;
        var top = sets.MaxBy(s => s.Weight?.Kilograms ?? 0)!.Weight;
        var reps = sets.Where(s => (s.Weight?.Kilograms ?? 0) == (top?.Kilograms ?? 0)).Min(s => s.Reps!.Value);
        var unit = top?.Unit ?? WeightUnit.Kg;
        var step = Step(exercise, unit);
        var loaded = top is { Value: > 0 };

        if (reps < range.Min && reserve is <= 0.5m)
        {
            if (!loaded)
                return new(OverloadAdvice.Repeat, top, reps, null, "Te quedaste por debajo del rango y sin margen: repite hasta llegar.");
            var lower = Math.Max(step, Math.Floor(top!.Value * 0.95m / step) * step);
            return lower >= top.Value
                ? new(
                    OverloadAdvice.Repeat,
                    top,
                    range.Min,
                    null,
                    "Te quedaste por debajo del rango y ya usas el peso mínimo: repite hasta llegar."
                )
                : new(
                    OverloadAdvice.ReduceWeight,
                    new(lower, unit),
                    range.Min,
                    null,
                    "Te quedaste por debajo del rango y sin margen: baja un poco el peso."
                );
        }
        if (reps >= range.Max && reserve is null or >= 1)
            return new(
                OverloadAdvice.IncreaseWeight,
                new((top?.Value ?? 0) + step, unit),
                range.Min,
                null,
                "Llegaste arriba del rango en todas las series: sube el peso."
            );
        if (loaded && reps >= range.Min && reserve >= 4)
            return new(
                OverloadAdvice.IncreaseWeight,
                new(top!.Value + step, unit),
                reps,
                null,
                "Te sobraban 4 o más repeticiones: sube el peso."
            );
        if (reps >= range.Max)
            return new(
                OverloadAdvice.Repeat,
                top,
                range.Max,
                null,
                "Llegaste arriba del rango, pero al límite: repite hasta que te sobre alguna."
            );
        if (reserve is 0)
            return new(OverloadAdvice.Repeat, top, reps, null, "Fuiste al límite: repite el mismo objetivo con más margen.");
        return new(OverloadAdvice.AddReps, top, reps + 1, null, "Mantén el peso y busca una repetición más por serie.");
    }

    private static OverloadSuggestion ForTime(SetEntry[] sets, decimal? reserve)
    {
        var weight = sets.MaxBy(s => s.Weight?.Kilograms ?? 0)!.Weight;
        var seconds = sets.Min(s => s.Duration!.Seconds);
        return reserve is 0
            ? new(OverloadAdvice.Repeat, weight, null, seconds, "Fuiste al límite: repite el mismo tiempo.")
            : new(OverloadAdvice.AddTime, weight, null, seconds + Math.Max(5, seconds / 10), "Aguanta un poco más que la última vez.");
    }

    /// <summary>El salto más pequeño habitual en un gimnasio.</summary>
    private static decimal Step(Exercise exercise, WeightUnit unit)
    {
        var bigLift = exercise.LoadType == LoadType.Barbell && exercise.Pattern is MovementPattern.Squat or MovementPattern.Hinge;
        var kilograms = exercise.LoadType switch
        {
            LoadType.Machine => 5m,
            LoadType.Dumbbell => 2m,
            _ => bigLift ? 5m : 2.5m,
        };
        if (unit == WeightUnit.Kg)
            return kilograms;
        return exercise.LoadType == LoadType.Machine || bigLift ? 10m : 5m;
    }
}
