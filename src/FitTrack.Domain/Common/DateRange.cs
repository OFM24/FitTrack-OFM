namespace FitTrack.Domain.Common;

/// <summary>Intervalo de fechas UTC: incluye el inicio y excluye el fin.</summary>
public sealed record DateRange
{
    public DateRange(DateTime from, DateTime to)
    {
        if (to < from)
            throw new DomainException("La fecha de fin no puede ser anterior a la de inicio.");
        (From, To) = (from, to);
    }

    public DateTime From { get; }
    public DateTime To { get; }
    public TimeSpan Length => To - From;

    public bool Contains(DateTime instant) => instant >= From && instant < To;
}
