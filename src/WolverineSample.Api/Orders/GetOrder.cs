using Wolverine.Attributes;

namespace WolverineSample.Api.Orders;

// Query: a plain message whose handler returns a value. Called with InvokeAsync<OrderResponse?>,
// which runs the handler inline (no queue, no outbox) and returns its result.
public record GetOrder(Guid Id);

// [NonTransactional]: AutoApplyTransactions would otherwise wrap this handler in an EF Core
// transaction (IOrderRepository depends on OrdersDbContext) and call SaveChangesAsync for a read.
[NonTransactional]
public static class GetOrderHandler
{
    public static async Task<OrderResponse?> Handle(GetOrder query, IOrderRepository orders, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(query.Id, cancellationToken);
        return order is null ? null : OrderResponse.From(order);
    }
}
