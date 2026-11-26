using System.Text.Json.Serialization;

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

public class Order
{
    public required Guid Id { get; init; }
    public required string Customer { get; init; }
    public required List<OrderLine> Lines { get; init; }
    public OrderStatus Status { get; set; } = OrderStatus.Placed;
}
