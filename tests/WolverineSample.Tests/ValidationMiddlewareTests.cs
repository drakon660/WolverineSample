using Alba;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using WolverineSample.Api.Audit;
using WolverineSample.Api.Users;
using WolverineSample.Api.Users.Registration;

namespace WolverineSample.Tests;

public class ValidationMiddlewareTests(AppFixture fixture) : IntegrationContext(fixture)
{
    [Fact]
    public async Task invalid_command_returns_400_does_not_reach_the_handler_and_is_audited_as_failure()
    {
        var startedAt = DateTimeOffset.UtcNow;

        var result = await Host.Scenario(x =>
        {
            x.Post.Json(new RegisterRequest("", "123")).ToUrl("/users/register");
            x.StatusCodeShouldBe(400);
        });

        var problem = await result.ReadAsJsonAsync<ValidationProblemDetails>();
        problem!.Errors.Keys.ShouldBe(["UserName", "Password"], ignoreOrder: true);

        // The saga Start handler never ran.
        (await RegistrationsSince(startedAt)).ShouldBeEmpty();

        var entry = (await AuditEntriesSince(startedAt)).ShouldHaveSingleItem();
        entry.MessageType.ShouldContain(nameof(RegisterUser), Case.Insensitive);
        entry.IsSuccess.ShouldBeFalse();
        entry.FinishedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task valid_command_reaches_the_handler_and_is_audited_as_success()
    {
        var startedAt = DateTimeOffset.UtcNow;
        var userName = $"valid-{Guid.NewGuid():N}"[..20];

        await Host.Scenario(x =>
        {
            x.Post.Json(new RegisterRequest(userName, "s3cret")).ToUrl("/users/register");
            x.StatusCodeShouldBe(202);
        });

        (await RegistrationsSince(startedAt)).ShouldHaveSingleItem();

        var entry = (await AuditEntriesSince(startedAt)).ShouldHaveSingleItem();
        entry.Subject.ShouldBe(userName);
        entry.IsSuccess.ShouldBeTrue();
    }

    private async Task<List<AuditEntry>> AuditEntriesSince(DateTimeOffset startedAt)
    {
        var factory = Host.Services.GetRequiredService<IDbContextFactory<AuditDbContext>>();
        await using var db = await factory.CreateDbContextAsync();
        return await db.AuditEntries.AsNoTracking().Where(x => x.StartedAt >= startedAt).ToListAsync();
    }

    private async Task<List<UserRegistration>> RegistrationsSince(DateTimeOffset startedAt)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        return await db.Registrations.AsNoTracking().Where(x => x.RequestedAt >= startedAt).ToListAsync();
    }
}
