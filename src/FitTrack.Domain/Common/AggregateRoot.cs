namespace FitTrack.Domain.Common;

public interface IDomainEvent;

/// <summary>Raíz de agregado: única puerta de entrada a sus entidades y origen de los eventos de dominio.</summary>
public abstract class AggregateRoot
{
    private readonly List<IDomainEvent> _events = [];

    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    protected void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);

    /// <summary>Entrega los eventos pendientes una sola vez.</summary>
    public IReadOnlyList<IDomainEvent> PullEvents()
    {
        IDomainEvent[] pending = [.. _events];
        _events.Clear();
        return pending;
    }
}
