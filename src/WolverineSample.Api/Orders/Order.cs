using System.Text.Json.Serialization;
using WolverineSample.Api.Domain;

namespace WolverineSample.Api.Orders;

[JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))]
public enum OrderStatus
{
    Placed,
    Confirmed,
    Shipped,
    // The required notification email could not be sent after all retries.
    ConfirmationFailed
}

public record OrderLine(string Sku, int Quantity);

// Thrown when an order is asked to do something its current status does not allow.
public class InvalidOrderStateException(string message) : Exception(message);

// Entity: state changes only through its methods, which enforce the status rules.
//
//   Placed ──Confirm()──► Confirmed ──Ship()──► Shipped
//     │
//     └──FailConfirmation()──► ConfirmationFailed
public class Order : Entity
{
    private readonly List<OrderLine> _lines = [];

    public string Customer { get; private set; } = "";
    public IReadOnlyList<OrderLine> Lines => _lines;
    public OrderStatus Status { get; private set; } = OrderStatus.Placed;

    // For EF Core.
    private Order()
    {
    }

    public static Order Place(string customer, IEnumerable<OrderLine> lines)
    {
        return Place(Guid.NewGuid(), customer, lines);
    }

    // Fixed id: used by the seed data.
    public static Order Place(Guid id, string customer, IEnumerable<OrderLine> lines)
    {
        var order = new Order { Id = id, Customer = customer };
        order._lines.AddRange(lines);
        return order;
    }

    // Idempotent: a redelivered OrderNotificationSent does not fail.
    public void Confirm()
    {
        if (Status == OrderStatus.Confirmed)
        {
            return;
        }

        Require(OrderStatus.Placed, nameof(Confirm));
        Status = OrderStatus.Confirmed;
    }

    // Idempotent for the same reason as Confirm.
    public void FailConfirmation()
    {
        if (Status == OrderStatus.ConfirmationFailed)
        {
            return;
        }

        Require(OrderStatus.Placed, nameof(FailConfirmation));
        Status = OrderStatus.ConfirmationFailed;
    }

    public void Ship()
    {
        Require(OrderStatus.Confirmed, nameof(Ship));
        Status = OrderStatus.Shipped;
    }

    private void Require(OrderStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidOrderStateException($"Order is {Status}; {action} requires {expected}.");
        }
    }
}
