using FitTrack.Domain.Common;
using FitTrack.Domain.Ports;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace Artifact.FitTrack.MySql.Context;

public class UnitOfWork(FitTrackDbContext db, IDomainEventDispatcher dispatcher) : IUnitOfWork
{
    public async Task SaveAsync(CancellationToken ct = default)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            while (true)
            {
                // Antes de guardar: una entidad borrada deja de seguirse y se perderían sus eventos.
                var events = db.ChangeTracker.Entries<AggregateRoot>().SelectMany(e => e.Entity.PullEvents()).ToList();
                await db.SaveChangesAsync(ct);
                if (events.Count == 0)
                    break;
                await dispatcher.DispatchAsync(events, ct); // Sus cambios, y sus propios eventos, en la siguiente vuelta.
            }
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            db.ChangeTracker.Clear();
            throw new ConflictException("Se ha hecho otro cambio a la vez. Recarga y vuelve a intentarlo.", ex);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is MySqlException { ErrorCode: MySqlErrorCode.DuplicateKeyEntry or MySqlErrorCode.LockDeadlock })
        {
            db.ChangeTracker.Clear(); // Lo que no se pudo guardar no debe volver a intentarse con el siguiente cambio.
            throw new ConflictException("Ya existe, o se acaba de crear a la vez. Recarga y vuelve a intentarlo.", ex);
        }
    }
}
