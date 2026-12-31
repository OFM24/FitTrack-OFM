using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FitTrack.Api.Tests;

/// <summary>Cuenta las lecturas que hace la aplicación en la base de datos.</summary>
public sealed class QueryCounter : DbCommandInterceptor
{
    private int _reads;

    public async Task<int> DuringAsync(Func<Task> action)
    {
        var before = Volatile.Read(ref _reads);
        await action();
        return Volatile.Read(ref _reads) - before;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData data,
        InterceptionResult<DbDataReader> result,
        CancellationToken ct = default
    )
    {
        Interlocked.Increment(ref _reads);
        return base.ReaderExecutingAsync(command, data, result, ct);
    }
}
