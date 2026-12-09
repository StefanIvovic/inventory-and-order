using Inventory.Api.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Inventory.Tests;

internal sealed class ConcurrentLocalUserInsert(string database, string tenant) : SaveChangesInterceptor
{
    private int raced;

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(eventData);
        var added = eventData.Context?.ChangeTracker.Entries<LocalUser>().FirstOrDefault(e => e.State == EntityState.Added);
        if (added is not null && Interlocked.Exchange(ref raced, 1) == 0)
        {
            await using var connection = new NpgsqlConnection(database);
            await connection.OpenAsync(cancellationToken);
            await using var insert = new NpgsqlCommand(
                """INSERT INTO local_users ("TenantId", "UserId", "UserType", "Email", "IsDisabled") VALUES (@tenant, @user, 'staff', 'raced@acme.test', false)""",
                connection);
            insert.Parameters.AddWithValue("tenant", tenant);
            insert.Parameters.AddWithValue("user", added.Entity.UserId);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
