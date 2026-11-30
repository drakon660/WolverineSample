using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wolverine;
using Wolverine.Http;
using WolverineSample.Api.Validation;

namespace WolverineSample.Api.Users.Registration;

public record RegisterRequest(string UserName, string Password);
public record RegistrationResponse(Guid Id, string Status);
public record PendingRegistration(Guid Id, string UserName, DateTimeOffset RequestedAt);

public static class RegistrationEndpoints
{
    [Tags("Users")]
    [WolverinePost("/users/register")]
    public static async Task<IResult> Register(RegisterRequest request, IMessageBus bus)
    {
        var id = Guid.NewGuid();
        try
        {
            await bus.InvokeAsync(new RegisterUser(id, request.UserName, request.Password));
        }
        catch (CommandValidationException e)
        {
            return Results.ValidationProblem(e.Errors);
        }

        return Results.Accepted($"/admin/registrations/{id}", new RegistrationResponse(id, "PendingApproval"));
    }

    // Admin side. No authorization here: it is a sample.
    [Tags("Admin")]
    [WolverineGet("/admin/registrations")]
    public static Task<List<PendingRegistration>> Pending(UsersDbContext db)
    {
        return db.Registrations.AsNoTracking()
            .OrderBy(x => x.RequestedAt)
            .Select(x => new PendingRegistration(x.Id, x.UserName, x.RequestedAt))
            .ToListAsync();
    }

    [Tags("Admin")]
    [WolverinePost("/admin/registrations/{id}/approve")]
    public static async Task<IResult> Approve(Guid id, IMessageBus bus)
    {
        return ToResult(await bus.InvokeAsync<RegistrationDecision>(new ApproveRegistration(id)));
    }

    [Tags("Admin")]
    [WolverinePost("/admin/registrations/{id}/reject")]
    public static async Task<IResult> Reject(Guid id, IMessageBus bus)
    {
        return ToResult(await bus.InvokeAsync<RegistrationDecision>(new RejectRegistration(id)));
    }

    private static IResult ToResult(RegistrationDecision decision)
    {
        return decision.Found ? Results.Ok(decision) : Results.NotFound();
    }
}
