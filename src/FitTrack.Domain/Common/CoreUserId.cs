namespace FitTrack.Domain.Common;

/// <summary>Identificador del usuario en la base de datos CORE del SSO (<c>usuarios.Guid</c>). Es lo único que se guarda de él.</summary>
public sealed record CoreUserId
{
    public CoreUserId(Guid value) => Value = value != Guid.Empty ? value : throw new DomainException("Falta el identificador del usuario.");

    public Guid Value { get; }

    public static CoreUserId Parse(string? text) =>
        Guid.TryParse(text, out var id) ? new(id) : throw new DomainException("El identificador del usuario no es válido.");

    public override string ToString() => Value.ToString();
}
