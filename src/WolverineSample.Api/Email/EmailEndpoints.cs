using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace WolverineSample.Api.Email;

public static class EmailEndpoints
{
    // Shows what the fake email server has "delivered".
    [Tags("Emails")]
    [WolverineGet("/emails")]
    public static IReadOnlyCollection<SentEmail> GetSent(FakeEmailSender emailSender)
    {
        return emailSender.Sent;
    }
}
