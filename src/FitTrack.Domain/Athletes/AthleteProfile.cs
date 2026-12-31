using FitTrack.Domain.Common;

namespace FitTrack.Domain.Athletes;

/// <summary>Lo que esta aplicación sabe de un usuario de CORE. Su nombre, su email y sus credenciales siguen solo allí.</summary>
public class AthleteProfile : AggregateRoot
{
    private AthleteProfile() { }

    public AthleteProfile(CoreUserId userId, DateTime nowUtc) => (UserId, CreatedAt) = (userId, nowUtc);

    public CoreUserId UserId { get; private set; } = null!;
    public WeightUnit PreferredUnit { get; private set; } = WeightUnit.Kg;
    public Weight? BodyWeight { get; private set; }
    public HeartRateZones? HeartRateZones { get; private set; }
    public PaceZones? PaceZones { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public void Update(WeightUnit preferredUnit, Weight? bodyWeight, HeartRateZones? heartRateZones, PaceZones? paceZones)
    {
        if (!Enum.IsDefined(preferredUnit))
            throw new DomainException("La unidad de peso no es válida.");
        if (bodyWeight is { Kilograms: < 20 or > 500 })
            throw new DomainException("El peso corporal debe estar entre 20 y 500 kg.");
        (PreferredUnit, BodyWeight, HeartRateZones, PaceZones) = (preferredUnit, bodyWeight, heartRateZones, paceZones);
    }
}

/// <summary>Cuatro límites de pulsaciones, de menor a mayor, que separan cinco zonas.</summary>
public sealed record HeartRateZones
{
    public HeartRateZones(IReadOnlyList<int> limits)
    {
        if (limits.Count != 4 || limits.Any(l => l is < 40 or > 240) || limits.Zip(limits.Skip(1)).Any(p => p.First >= p.Second))
            throw new DomainException("Las zonas de frecuencia cardíaca necesitan cuatro límites crecientes, entre 40 y 240.");
        Limits = [.. limits];
    }

    public IReadOnlyList<int> Limits { get; }

    public int ZoneOf(int beatsPerMinute) => 1 + Limits.Count(l => beatsPerMinute >= l);

    public bool Equals(HeartRateZones? other) => other is not null && Limits.SequenceEqual(other.Limits);

    public override int GetHashCode() => Limits.Aggregate(0, HashCode.Combine);
}

/// <summary>Cuatro ritmos en segundos por kilómetro, de más lento a más rápido, que separan cinco zonas.</summary>
public sealed record PaceZones
{
    public PaceZones(IReadOnlyList<int> limits)
    {
        if (limits.Count != 4 || limits.Any(l => l is < 120 or > 1200) || limits.Zip(limits.Skip(1)).Any(p => p.First <= p.Second))
            throw new DomainException(
                "Las zonas de ritmo necesitan cuatro límites, del más lento al más rápido, entre 2:00 y 20:00 por km."
            );
        Limits = [.. limits];
    }

    public IReadOnlyList<int> Limits { get; }

    public int ZoneOf(Pace pace) => 1 + Limits.Count(l => pace.SecondsPerKilometer <= l);

    public bool Equals(PaceZones? other) => other is not null && Limits.SequenceEqual(other.Limits);

    public override int GetHashCode() => Limits.Aggregate(0, HashCode.Combine);
}
