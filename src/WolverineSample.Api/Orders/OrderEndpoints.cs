using Microsoft.AspNetCore.Mvc;
using Wolverine;
using Wolverine.Http;

namespace WolverineSample.Api.Orders;

// Wolverine.Http endpoints. IOrderRepository depends on OrdersDbContext, so every endpoint here
// gets Wolverine's EF Core transactional middleware (AutoApplyTransactions): SaveChangesAsync +
// commit are generated around the method, and cascaded messages go through the outbox in the
// same transaction.
public static class OrderEndpoints
{
    // Binding with separate parameters:
    //   status     - simple type, not in the route, so Wolverine reads it from the query string (?status=Confirmed)
    //   maxResults - from the "x-max-results" request header; a missing header gives null
    //   orders     - anything else is a service
    // GET /orders?status=Confirmed   with header   x-max-results: 2
    [Tags("Orders")]
    [WolverineGet("/orders")]
    public static async Task<List<OrderResponse>> GetAll(
        OrderStatus? status,
        [FromHeader(Name = "x-max-results")] int? maxResults,
        IOrderRepository orders)
    {
        var all = await orders.GetAllAsync(status, maxResults);
        return all.Select(OrderResponse.From).ToList();
    }

    // Binding with [AsParameters]: route, query string and header values in one record.
    // GET /customers/Ada/orders?page=2&pageSize=10   with header   x-caller: backoffice
    [Tags("Orders")]
    [WolverineGet("/customers/{Customer}/orders")]
    public static async Task<CustomerOrdersResponse> GetByCustomer([AsParameters] CustomerOrdersRequest request, IOrderRepository orders)
    {
        // Missing query values bind as 0, so fall back to the first page of 10.
        var page = request.Page < 1 ? 1 : request.Page;
        var pageSize = request.PageSize < 1 ? 10 : request.PageSize;

        var found = await orders.GetByCustomerAsync(request.Customer, page, pageSize);
        return new CustomerOrdersResponse(request.Customer, page, pageSize, request.Caller, found.Select(OrderResponse.From).ToList());
    }

    [Tags("Orders")]
    [WolverineGet("/orders/{id}")]
    // Goes through the GetOrder query handler instead of the repository.
    public static async Task<IResult> Get(Guid id, IMessageBus bus)
    {
        var order = await bus.InvokeAsync<OrderResponse?>(new GetOrder(id));
        return order is null ? Results.NotFound() : Results.Ok(order);
    }

    // The first tuple item is the HTTP response (CreationResponse = 201 + Location header).
    // Every other item is a cascaded message: OrderPlaced is written to the outbox in the SAME
    // transaction as the new order. If the insert fails, the exception bubbles up (500) and
    // OrderPlaced is never sent.
    [Tags("Orders")]
    [WolverinePost("/orders")]
    public static (OrderCreationResponse, OrderPlaced) Place(PlaceOrder command, IOrderRepository orders)
    {
        var order = Order.Place(command.Customer, command.Lines ?? []);
        orders.Add(order);

        return (new OrderCreationResponse(order.Id, $"/orders/{order.Id}"), new OrderPlaced(order.Id));
    }

    // Order.Ship() enforces the status rule. No SaveChangesAsync here: the transactional
    // middleware saves the status change.
    [Tags("Orders")]
    [WolverinePost("/orders/{id}/ship")]
    public static async Task<IResult> Ship(Guid id, IOrderRepository orders)
    {
        var order = await orders.GetForUpdateAsync(id);
        if (order is null)
        {
            return Results.NotFound();
        }

        try
        {
            order.Ship();
        }
        catch (InvalidOrderStateException e)
        {
            return Results.Problem(detail: e.Message, statusCode: 400);
        }

        return Results.Ok(OrderResponse.From(order));
    }
}
