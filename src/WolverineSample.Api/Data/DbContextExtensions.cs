using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace WolverineSample.Api.Data;

public static class DbContextExtensions
{
    // EnsureCreated does nothing when the database already exists (OrdersDbContext creates it),
    // so every other DbContext creates its own tables explicitly when they are missing.
    public static async Task EnsureTablesAsync(this DbContext db, string probeTable, CancellationToken cancellationToken = default)
    {
        var exists = await db.Database
            .SqlQuery<int>($"SELECT CASE WHEN OBJECT_ID({probeTable}) IS NULL THEN 0 ELSE 1 END AS [Value]")
            .SingleAsync(cancellationToken);

        if (exists == 0)
        {
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync(cancellationToken);
        }
    }
}
