namespace FitTrack.Domain.Common;

public sealed record Repetitions
{
    public const int Max = 1000;

    public Repetitions(int value) =>
        Value = value is > 0 and <= Max ? value : throw new DomainException($"Las repeticiones van de 1 a {Max}.");

    public int Value { get; }
}

public sealed record Distance
{
    public const decimal MaxMeters = 1_000_000m;

    public Distance(decimal meters)
    {
        meters = decimal.Round(meters, 1, MidpointRounding.AwayFromZero);
        Meters = meters is > 0 and <= MaxMeters
            ? meters
            : throw new DomainException("La distancia debe ser mayor que cero (máximo 1000 km).");
    }

    public decimal Meters { get; }
    public decimal Kilometers => Meters / 1000m;

    public static Distance FromKilometers(decimal kilometers) => new(kilometers * 1000m);
}

/// <summary>Duración en segundos enteros.</summary>
public sealed record Duration
{
    public const int MaxSeconds = 7 * 24 * 3600;

    public Duration(int seconds) =>
        Seconds = seconds is > 0 and <= MaxSeconds
            ? seconds
            : throw new DomainException("La duración debe ser mayor que cero (máximo 7 días).");

    public int Seconds { get; }
}

/// <summary>Ritmo: segundos por kilómetro. Se calcula siempre, no se guarda.</summary>
public sealed record Pace
{
    public Pace(Distance distance, Duration duration) => SecondsPerKilometer = duration.Seconds / distance.Kilometers;

    public decimal SecondsPerKilometer { get; }

    public override string ToString()
    {
        var seconds = (int)decimal.Round(SecondsPerKilometer, MidpointRounding.AwayFromZero);
        return $"{seconds / 60}:{seconds % 60:00} /km";
    }
}

public enum EffortScale
{
    Rpe,
    Rir,
}

/// <summary>Esfuerzo percibido, en la escala en la que se anotó: RPE de 1 a 10 o repeticiones en reserva (RIR) de 0 a 5.</summary>
public sealed record Rpe
{
    public Rpe(decimal value, EffortScale scale = EffortScale.Rpe)
    {
        var valid = scale switch
        {
            EffortScale.Rpe => value is >= 1 and <= 10 && value * 2 % 1 == 0,
            EffortScale.Rir => value is >= 0 and <= 5 && value % 1 == 0,
            _ => false,
        };
        if (!valid)
            throw new DomainException(
                scale == EffortScale.Rir ? "El RIR va de 0 a 5, sin decimales." : "El RPE va de 1 a 10, en medios puntos."
            );
        (Value, Scale) = (value, scale);
    }

    public decimal Value { get; }
    public EffortScale Scale { get; }

    /// <summary>Repeticiones que quedaban en reserva: RPE 8 equivale a RIR 2.</summary>
    public decimal InReserve => Scale == EffortScale.Rir ? Value : 10 - Value;
}
