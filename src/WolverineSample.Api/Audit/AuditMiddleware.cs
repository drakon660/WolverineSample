using Microsoft.EntityFrameworkCore;
using Wolverine;

namespace WolverineSample.Api.Audit;

// Wolverine middleware: the generated handler code becomes, in effect,
//
//   var audit = Before(envelope);
//   try
//   {
//       handler(...);            // + commit, when the handler uses a transaction
//       AfterCommit(audit);      // only reached when everything above succeeded
//   }
//   finally
//   {
//       await Finally(audit);    // always: saves the entry, IsSuccess still false on failure
//   }
//
// Applied in Program.cs only to handlers of messages in the WolverineSample.Api.Users namespace.
public static class AuditMiddleware
{
    // The returned AuditEntry is passed to AfterCommit and Finally.
    public static AuditEntry Before(Envelope envelope) => new()
    {
        MessageType = envelope.MessageType ?? envelope.Message?.GetType().Name ?? "unknown",
        MessageId = envelope.Id,
        Subject = (envelope.Message as IAuditable)?.AuditSubject
    };

    // Runs after the handler (and its transaction, if any) succeeded. Not After: that runs before the commit.
    public static void AfterCommit(AuditEntry audit) => audit.IsSuccess = true;

    // Runs like a finally block, even when the handler threw.
    public static async Task Finally(AuditEntry audit, IDbContextFactory<AuditDbContext> factory, CancellationToken cancellationToken)
    {
        audit.FinishedAt = DateTimeOffset.UtcNow;

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.AuditEntries.Add(audit);
        await db.SaveChangesAsync(cancellationToken);
    }
}

public static class AuditEndpoints
{
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/audit", async (IDbContextFactory<AuditDbContext> factory) =>
        {
            await using var db = await factory.CreateDbContextAsync();
            return await db.AuditEntries.AsNoTracking().OrderByDescending(x => x.StartedAt).Take(50).ToListAsync();
        }).WithTags("Audit");

        return app;
    }
}
