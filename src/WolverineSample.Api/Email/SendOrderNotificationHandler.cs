using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.Runtime.Handlers;

namespace WolverineSample.Api.Email;

// Replies to the order side. Exactly one of these is published per notification message.
public record OrderNotificationSent(Guid OrderId);
public record OrderNotificationFailed(Guid OrderId, string Reason);

// Knows only about email, not about orders or the database.
public static class SendOrderNotificationHandler
{
    public const int MaxAttempts = 4;

    // Wolverine calls this once at startup to set error handling for this handler only.
    public static void Configure(HandlerChain chain)
    {
        chain.OnException<EmailDeliveryException>().RetryTimes(MaxAttempts - 1);
    }

    // Handles V2 only. V1 messages arrive here via SendOrderNotificationUpgradeHandler.
    public static async Task<object> Handle(
        SendOrderNotificationV2 message,
        Envelope envelope,
        IEmailSender emailSender,
        CancellationToken cancellationToken)
    {
        try
        {
            await emailSender.SendAsync(
                to: message.Recipient,
                subject: message.Subject,
                body: $"Hi {message.Recipient}, your order {message.OrderId} is confirmed.",
                cancellationToken);
        }
        catch (EmailDeliveryException ex) when (envelope.Attempts >= MaxAttempts)
        {
            // Out of retries: report the failure instead of throwing, so the message completes
            // and the order side can react. Earlier attempts rethrow and are retried.
            return new OrderNotificationFailed(message.OrderId, ex.Message);
        }

        return new OrderNotificationSent(message.OrderId);
    }
}
