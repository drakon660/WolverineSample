namespace WolverineSample.Api.Email;

public static class EmailEndpoints
{
    // Shows what the fake email server has "delivered".
    public static IEndpointRouteBuilder MapEmailEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/emails", (FakeEmailSender emailSender) => emailSender.Sent).WithTags("Emails");
        return app;
    }
}
