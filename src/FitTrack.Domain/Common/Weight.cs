namespace FitTrack.Domain.Common;

public enum WeightUnit
{
    Kg,
    Lb,
}

/// <summary>Peso con la unidad en la que se anotó. Se compara y se opera en kilogramos.</summary>
public sealed record Weight
{
    public const decimal KgPerLb = 0.45359237m;
    public const decimal Max = 2000m;

    public Weight(decimal value, WeightUnit unit)
    {
        if (value < 0)
            throw new DomainException("El peso no puede ser negativo.");
        if (value > Max)
            throw new DomainException($"El peso no puede pasar de {Max:0}.");
        if (!Enum.IsDefined(unit))
            throw new DomainException("La unidad de peso no es válida.");
        (Value, Unit) = (decimal.Round(value, 2, MidpointRounding.AwayFromZero), unit);
    }

    public decimal Value { get; }
    public WeightUnit Unit { get; }
    public decimal Kilograms => ToKilograms(Value, Unit);

    public Weight In(WeightUnit unit) => unit == Unit ? this : new(FromKilograms(Kilograms, unit), unit);

    public static decimal ToKilograms(decimal value, WeightUnit unit) => unit == WeightUnit.Kg ? value : value * KgPerLb;

    public static decimal FromKilograms(decimal kilograms, WeightUnit unit) => unit == WeightUnit.Kg ? kilograms : kilograms / KgPerLb;
}
