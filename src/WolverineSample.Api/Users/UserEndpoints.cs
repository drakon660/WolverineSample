using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.Http;

namespace WolverineSample.Api.Users;

public static class UserEndpoints
{
    // Like a controller calling MediatR: the endpoint invokes a Wolverine handler inline.
    // Going through the bus is what lets AuditMiddleware (a handler policy) wrap the call.
    [Tags("Users")]
    [WolverinePost("/users/authenticate")]
    public static async Task<IResult> Authenticate(AuthenticateUser command, IMessageBus bus)
    {
        try
        {
            return Results.Ok(await bus.InvokeAsync<AuthenticationResult>(command));
        }
        catch (InvalidCredentialsException)
        {
            return Results.Unauthorized();
        }
    }
}
