using WolverineSample.Api.Data;
using WolverineSample.Api.Email;

namespace WolverineSample.Api.Orders;

// Order confirmation flow (all messages go through Wolverine's durable inbox/outbox):
//
//   POST /orders ─► OrderPlaced ─► OrderPlacedHandler ─► SendOrderNotificationV2
//                                                            │ (SendOrderNotificationHandler, Email/)
//                                          ┌─────────────────┴─────────────────┐
//                                OrderNotificationSent              OrderNotificationFailed
//                                          │                                   │
//                                  order = Confirmed              order = ConfirmationFailed
//
// The notification is required: the order is Confirmed only after the email went out.
public static class OrderPlacedHandler
{
    public static async Task<SendOrderNotificationV2?> Handle(OrderPlaced message, OrdersDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var order = await db.Orders.FindAsync([message.OrderId], cancellationToken);
        if (order is null)
        {
            logger.LogWarning("Order {OrderId} not found; skipping notification", message.OrderId);
            return null;
        }

        // Cascaded through the outbox; the order stays Placed until the email handler replies.
        return new SendOrderNotificationV2(order.Id, Recipient: order.Customer, Subject: $"Order {order.Id} confirmed");
    }
}

public static class OrderNotificationHandler
{
    // Both saved by the EF Core transactional middleware.
    public static async Task Handle(OrderNotificationSent message, OrdersDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var order = await db.Orders.FindAsync([message.OrderId], cancellationToken);
        if (order is null)
        {
            return;
        }

        order.Status = OrderStatus.Confirmed;
        logger.LogInformation("Order {OrderId} confirmed", order.Id);
    }

    public static async Task Handle(OrderNotificationFailed message, OrdersDbContext db, ILogger logger, CancellationToken cancellationToken)
    {
        var order = await db.Orders.FindAsync([message.OrderId], cancellationToken);
        if (order is null)
        {
            return;
        }

        order.Status = OrderStatus.ConfirmationFailed;
        logger.LogWarning("Order {OrderId} not confirmed: notification email failed", order.Id);
    }
}
