using Microsoft.EntityFrameworkCore;
using Wolverine.EntityFrameworkCore;
using WolverineSample.Api.Data;

namespace WolverineSample.Api.Orders;

// Plain ASP.NET Core Minimal API. Wolverine is used only for messaging behind these endpoints.
public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        var orders = app.MapGroup("/orders").WithTags("Orders");

        orders.MapGet("/", GetAll);
        orders.MapGet("/{id:guid}", Get).WithName("GetOrder");
        orders.MapPost("/", Place);
        orders.MapPost("/{id:guid}/ship", Ship);

        return app;
    }

    private static Task<List<Order>> GetAll(OrdersDbContext db) =>
        db.Orders.AsNoTracking().OrderBy(x => x.Customer).ToListAsync();

    private static async Task<IResult> Get(Guid id, OrdersDbContext db) =>
        await db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id) is { } order
            ? Results.Ok(order)
            : Results.NotFound();

    // IDbContextOutbox gives Minimal API the same guarantee Wolverine handlers get: the new order
    // and the OrderPlaced message are saved in ONE transaction. If the insert fails, the exception
    // bubbles up (500) and OrderPlaced is never sent.
    private static async Task<IResult> Place(PlaceOrder command, IDbContextOutbox<OrdersDbContext> outbox)
    {
        var order = new Order
        {
            Id = Guid.NewGuid(),
            Customer = command.Customer,
            Lines = command.Lines?.ToList() ?? []
        };

        outbox.DbContext.Orders.Add(order);
        await outbox.PublishAsync(new OrderPlaced(order.Id));

        // Commits the order + outbox row, then hands OrderPlaced to its local queue.
        await outbox.SaveChangesAndFlushMessagesAsync();

        var url = $"/orders/{order.Id}";
        return Results.Created(url, new OrderCreationResponse(order.Id, url));
    }

    private static async Task<IResult> Ship(Guid id, OrdersDbContext db)
    {
        var order = await db.Orders.FindAsync(id);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (order.Status != OrderStatus.Confirmed)
        {
            return Results.Problem(detail: $"Order is {order.Status}; only confirmed orders can ship.", statusCode: 400);
        }

        order.Status = OrderStatus.Shipped;
        await db.SaveChangesAsync();
        return Results.Ok(order);
    }
}
