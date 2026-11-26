using Wolverine;

namespace WolverineSample.Api.Users;

public static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        // Like a controller calling MediatR: the endpoint invokes a Wolverine handler inline.
        // Going through the bus is what lets AuditMiddleware wrap the call.
        app.MapPost("/users/authenticate", async (AuthenticateUser command, IMessageBus bus) =>
        {
            try
            {
                return Results.Ok(await bus.InvokeAsync<AuthenticationResult>(command));
            }
            catch (InvalidCredentialsException)
            {
                return Results.Unauthorized();
            }
        }).WithTags("Users");

        return app;
    }
}
