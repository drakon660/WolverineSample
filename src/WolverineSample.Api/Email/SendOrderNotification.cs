using Wolverine.Attributes;

namespace WolverineSample.Api.Email;

// Message versioning example.
//
// Both classes share the message type name "send-order-notification"; [MessageIdentity] gives them
// versioned content types (application/vnd.send-order-notification.v1+json / .v2+json).
//
// New code publishes only V2. V1 stays so messages that are still in flight (already in the
// durable inbox when V2 is deployed, or sent by an older service) are not lost: a small handler
// upgrades each V1 into V2. Delete V1 and its handler once no V1 messages can arrive any more.

// Version 1: do not publish from new code.
[MessageIdentity("send-order-notification")]
public record SendOrderNotification(Guid OrderId, string Customer);

// Version 2: Customer renamed to Recipient; the sender now chooses the Subject.
[MessageIdentity("send-order-notification", Version = 2)]
public record SendOrderNotificationV2(Guid OrderId, string Recipient, string Subject);

public static class SendOrderNotificationUpgradeHandler
{
    // Returned V2 is cascaded and handled by SendOrderNotificationHandler.
    public static SendOrderNotificationV2 Handle(SendOrderNotification v1)
    {
        return new SendOrderNotificationV2(v1.OrderId, Recipient: v1.Customer, Subject: $"Order {v1.OrderId} confirmed");
    }
}
