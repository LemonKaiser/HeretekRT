using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Content.Server.Database;

public abstract partial class ServerDbBase
{
    private async Task<T> WriteWh40kTransactionAsync<T>(Func<ServerDbContext, Task<T>> action, CancellationToken cancel)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await using var guard = await GetDb(cancel);
                var db = guard.DbContext;
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancel);
                var result = await action(db);
                await db.SaveChangesAsync(cancel);
                await transaction.CommitAsync(cancel);
                return result;
            }
            catch (Exception error) when (attempt + 1 < Wh40kMutationRetryLimit && IsRetryableWh40kWrite(error))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10 * (attempt + 1)), cancel);
            }
        }
    }

    private static bool IsRetryableWh40kWrite(Exception error)
    {
        if (error is DbUpdateConcurrencyException) return true;
        if (error is DbUpdateException && error.InnerException is {} inner) error = inner;
        return error is SqliteException { SqliteErrorCode: 5 or 6 } or
            SqliteException { SqliteExtendedErrorCode: 1555 or 2067 } or
            PostgresException { SqlState: "23505" or "40001" or "40P01" };
    }
}
