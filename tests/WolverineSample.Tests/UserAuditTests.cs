using Alba;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using WolverineSample.Api.Audit;
using WolverineSample.Api.Orders;
using WolverineSample.Api.Users;

namespace WolverineSample.Tests;

public class UserAuditTests(AppFixture fixture) : IntegrationContext(fixture)
{
    [Fact]
    public async Task successful_authentication_returns_a_token_and_is_audited_as_success()
    {
        var startedAt = DateTimeOffset.UtcNow;

        var result = await Host.Scenario(x =>
        {
            x.Post.Json(new AuthenticateUser("alice", "password1")).ToUrl("/users/authenticate");
            x.StatusCodeShouldBe(200);
        });

        var auth = await result.ReadAsJsonAsync<AuthenticationResult>();
        auth!.Token.ShouldStartWith("fake-token-");

        var entry = (await AuditEntriesSince(startedAt)).ShouldHaveSingleItem();
        entry.Subject.ShouldBe("alice");
        entry.IsSuccess.ShouldBeTrue();
        entry.FinishedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task failed_authentication_returns_401_and_is_still_audited_as_failure()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var userName = $"intruder-{Guid.NewGuid():N}";

        await Host.Scenario(x =>
        {
            x.Post.Json(new AuthenticateUser(userName, "wrong")).ToUrl("/users/authenticate");
            x.StatusCodeShouldBe(401);
        });

        var entry = (await AuditEntriesSince(startedAt)).ShouldHaveSingleItem();
        entry.Subject.ShouldBe(userName);
        entry.IsSuccess.ShouldBeFalse();
    }

    [Fact]
    public async Task order_handlers_are_not_audited()
    {
        var startedAt = DateTimeOffset.UtcNow;

        await TrackedHttpCall(x => x.Post.Json(new PlaceOrder("Ada", [new OrderLine("WIDGET-1", 1)])).ToUrl("/orders"));

        (await AuditEntriesSince(startedAt)).ShouldBeEmpty();
    }

    // The test classes run one at a time (same xUnit collection), so "since the test started" isolates each test.
    private async Task<List<AuditEntry>> AuditEntriesSince(DateTimeOffset startedAt)
    {
        var factory = Host.Services.GetRequiredService<IDbContextFactory<AuditDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        return await db.AuditEntries.AsNoTracking().Where(x => x.StartedAt >= startedAt).ToListAsync();
    }
}
