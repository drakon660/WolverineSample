namespace WolverineSample.Api.Orders;

// HTTP request body for POST /orders
public record PlaceOrder(string Customer, IReadOnlyList<OrderLine> Lines);

// HTTP response body for POST /orders (201, Location header = Url)
public record OrderCreationResponse(Guid Id, string Url);

// Published through the outbox by POST /orders, handled asynchronously by OrderPlacedHandler
public record OrderPlaced(Guid OrderId);
