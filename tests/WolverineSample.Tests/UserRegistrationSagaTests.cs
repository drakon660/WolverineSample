using Alba;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using WolverineSample.Api.Users;
using WolverineSample.Api.Users.Registration;

namespace WolverineSample.Tests;

public class UserRegistrationSagaTests(AppFixture fixture) : IntegrationContext(fixture)
{
    [Fact]
    public async Task a_user_can_authenticate_only_after_an_admin_approves_the_registration()
    {
        var userName = NewUserName();
        var id = await Register(userName, "s3cret");

        // Pending: saga row exists, no user yet.
        await Authenticate(userName, "s3cret", expectedStatus: 401);
        (await PendingRegistrationIds()).ShouldContain(id);

        await Host.Scenario(x =>
        {
            x.Post.Url($"/admin/registrations/{id}/approve");
            x.StatusCodeShouldBe(200);
        });

        // Approved: saga completed (row deleted) and the user exists, in one transaction.
        (await PendingRegistrationIds()).ShouldNotContain(id);
        await Authenticate(userName, "s3cret", expectedStatus: 200);
        await Authenticate(userName, "wrong", expectedStatus: 401);
    }

    [Fact]
    public async Task a_rejected_registration_can_never_authenticate()
    {
        var userName = NewUserName();
        var id = await Register(userName, "s3cret");

        await Host.Scenario(x =>
        {
            x.Post.Url($"/admin/registrations/{id}/reject");
            x.StatusCodeShouldBe(200);
        });

        (await PendingRegistrationIds()).ShouldNotContain(id);
        await Authenticate(userName, "s3cret", expectedStatus: 401);

        // Already decided: the saga is gone, so a late approval finds nothing.
        await Host.Scenario(x =>
        {
            x.Post.Url($"/admin/registrations/{id}/approve");
            x.StatusCodeShouldBe(404);
        });
    }

    [Fact]
    public async Task approving_an_unknown_registration_returns_404()
    {
        await Host.Scenario(x =>
        {
            x.Post.Url($"/admin/registrations/{Guid.NewGuid()}/approve");
            x.StatusCodeShouldBe(404);
        });
    }

    [Fact]
    public async Task the_password_is_stored_hashed()
    {
        var userName = NewUserName();
        var id = await Register(userName, "s3cret");

        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        var registration = await db.Registrations.AsNoTracking().SingleAsync(x => x.Id == id);

        registration.PasswordHash.ShouldNotBe("s3cret");
        Passwords.Verify(registration.PasswordHash, "s3cret").ShouldBeTrue();
    }

    private static string NewUserName()
    {
        return $"user-{Guid.NewGuid():N}"[..20];
    }

    private async Task<Guid> Register(string userName, string password)
    {
        var result = await Host.Scenario(x =>
        {
            x.Post.Json(new RegisterRequest(userName, password)).ToUrl("/users/register");
            x.StatusCodeShouldBe(202);
        });

        var response = await result.ReadAsJsonAsync<RegistrationResponse>();
        return response!.Id;
    }

    private Task Authenticate(string userName, string password, int expectedStatus)
    {
        return Host.Scenario(x =>
        {
            x.Post.Json(new AuthenticateUser(userName, password)).ToUrl("/users/authenticate");
            x.StatusCodeShouldBe(expectedStatus);
        });
    }

    private async Task<List<Guid>> PendingRegistrationIds()
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<UsersDbContext>();
        return await db.Registrations.AsNoTracking().Select(x => x.Id).ToListAsync();
    }
}
