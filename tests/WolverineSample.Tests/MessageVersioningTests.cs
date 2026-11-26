using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Wolverine.Tracking;
using WolverineSample.Api.Email;

namespace WolverineSample.Tests;

public class MessageVersioningTests(AppFixture fixture) : IntegrationContext(fixture)
{
    [Fact]
    public async Task an_old_v1_message_is_upgraded_and_handled_as_v2()
    {
        var orderId = Guid.NewGuid();
        var recipient = $"v1-{Guid.NewGuid():N}";

        // What older code would still publish.
        var tracked = await Host.SendMessageAndWaitAsync(new SendOrderNotification(orderId, Customer: recipient));

        // V1 upgraded to V2, then V2 handled as usual.
        tracked.Executed.SingleMessage<SendOrderNotificationV2>().Recipient.ShouldBe(recipient);
        tracked.Executed.SingleMessage<OrderNotificationSent>().OrderId.ShouldBe(orderId);

        var email = Host.Services.GetRequiredService<FakeEmailSender>().Sent.Single(x => x.To == recipient);
        email.Subject.ShouldBe($"Order {orderId} confirmed");
    }
}
