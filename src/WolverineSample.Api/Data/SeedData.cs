using Microsoft.EntityFrameworkCore;
using WolverineSample.Api.Orders;

namespace WolverineSample.Api.Data;

// Fake orders added when the database is created. Fixed ids so WolverineSample.Api.http can use them.
public static class SeedData
{
    public static readonly Guid ConfirmedOrderId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid ShippedOrderId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid PlacedOrderId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    public static IReadOnlyList<Order> Orders() =>
    [
        new()
        {
            Id = ConfirmedOrderId,
            Customer = "Ada Lovelace",
            Lines = [new("WIDGET-1", 2), new("GADGET-7", 1)],
            Status = OrderStatus.Confirmed
        },
        new()
        {
            Id = ShippedOrderId,
            Customer = "Grace Hopper",
            Lines = [new("SPROCKET-3", 10)],
            Status = OrderStatus.Shipped
        },
        new()
        {
            Id = PlacedOrderId,
            Customer = "Alan Turing",
            Lines = [new("WIDGET-1", 1)],
            Status = OrderStatus.Placed
        }
    ];

    public static async Task SeedAsync(DbContext context, CancellationToken cancellationToken)
    {
        var orders = context.Set<Order>();
        if (await orders.AnyAsync(cancellationToken))
        {
            return;
        }

        orders.AddRange(Orders());
        await context.SaveChangesAsync(cancellationToken);
    }
}
