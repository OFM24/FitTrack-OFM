namespace FitTrack.Domain.Common;

/// <summary>Una regla de negocio no se cumple. El mensaje se muestra al usuario.</summary>
public class DomainException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>No existe, o es de otro usuario: desde fuera no se distingue.</summary>
public class NotFoundException(string message) : DomainException(message);

public class ForbiddenException(string message) : DomainException(message);

public class ConflictException(string message, Exception? inner = null) : DomainException(message, inner);
