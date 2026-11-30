using Microsoft.AspNetCore.Mvc;
using Wolverine.Http;

namespace WolverineSample.Api.Orders;

// HTTP request body for POST /orders
public record PlaceOrder(string Customer, IReadOnlyList<OrderLine> Lines);

// HTTP response body for POST /orders. Deriving from CreationResponse makes Wolverine.Http
// return 201 with the Location header set to Url.
public record OrderCreationResponse(Guid Id, string Url) : CreationResponse(Url);

// HTTP response body for the order endpoints. The Order entity itself is not exposed.
public record OrderResponse(Guid Id, string Customer, IReadOnlyList<OrderLine> Lines, OrderStatus Status)
{
    public static OrderResponse From(Order order)
    {
        return new OrderResponse(order.Id, order.Customer, order.Lines, order.Status);
    }
}

// Input for GET /customers/{Customer}/orders. [AsParameters] binds each property from the source
// named by its attribute.
public record CustomerOrdersRequest(
    [FromRoute] string Customer,
    [FromQuery] int Page,
    [FromQuery] int PageSize,
    [FromHeader(Name = "x-caller")] string? Caller);

// Echoes the bound values, so the binding is visible in the response.
public record CustomerOrdersResponse(string Customer, int Page, int PageSize, string? Caller, IReadOnlyList<OrderResponse> Orders);

// Published through the outbox by POST /orders, handled asynchronously by OrderPlacedHandler
public record OrderPlaced(Guid OrderId);
