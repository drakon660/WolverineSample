using Alba;
using Shouldly;
using WolverineSample.Api.Data;
using WolverineSample.Api.Orders;

namespace WolverineSample.Tests;

public class OrderEndpointTests(AppFixture fixture) : IntegrationContext(fixture)
{
    private static readonly PlaceOrder ValidOrder = new("Ada", [new OrderLine("WIDGET-1", 2)]);

    [Fact]
    public async Task placing_an_order_returns_201_and_confirms_it_asynchronously()
    {
        var (tracked, result) = await TrackedHttpCall(x =>
        {
            x.Post.Json(ValidOrder).ToUrl("/orders");
            x.StatusCodeShouldBe(201);
        });

        var created = await result.ReadAsJsonAsync<OrderCreationResponse>();
        created.ShouldNotBeNull();
        result.Context.Response.Headers.Location.ToString().ShouldBe($"/orders/{created.Id}");

        tracked.Executed.SingleMessage<OrderPlaced>().OrderId.ShouldBe(created.Id);

        var order = await Host.GetAsJson<OrderResponse>($"/orders/{created.Id}");
        order.ShouldNotBeNull();
        order.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task listing_orders_includes_the_seeded_orders()
    {
        var orders = await Host.GetAsJson<List<OrderResponse>>("/orders");

        orders.ShouldNotBeNull();
        orders.Select(x => x.Id).ShouldContain(SeedData.ConfirmedOrderId);
        orders.Select(x => x.Id).ShouldContain(SeedData.ShippedOrderId);
        orders.Select(x => x.Id).ShouldContain(SeedData.PlacedOrderId);
    }

    [Fact]
    public async Task getting_a_seeded_order_returns_its_lines()
    {
        var order = await Host.GetAsJson<OrderResponse>($"/orders/{SeedData.ConfirmedOrderId}");

        order.ShouldNotBeNull();
        order.Customer.ShouldBe("Ada Lovelace");
        order.Lines.Count.ShouldBe(2);
    }

    [Fact]
    public async Task shipping_a_seeded_order_that_is_only_placed_returns_400()
    {
        await Host.Scenario(x =>
        {
            x.Post.Url($"/orders/{SeedData.PlacedOrderId}/ship");
            x.StatusCodeShouldBe(400);
        });
    }

    [Fact]
    public async Task getting_an_unknown_order_returns_404()
    {
        await Host.Scenario(x =>
        {
            x.Get.Url($"/orders/{Guid.NewGuid()}");
            x.StatusCodeShouldBe(404);
        });
    }

    [Fact]
    public async Task shipping_a_confirmed_order_marks_it_shipped()
    {
        var id = await PlaceConfirmedOrder();

        var result = await Host.Scenario(x =>
        {
            x.Post.Url($"/orders/{id}/ship");
            x.StatusCodeShouldBe(200);
        });

        var order = await result.ReadAsJsonAsync<OrderResponse>();
        order.ShouldNotBeNull();
        order.Status.ShouldBe(OrderStatus.Shipped);

        // Saved by the transactional middleware, not just changed in memory.
        var reloaded = await Host.GetAsJson<OrderResponse>($"/orders/{id}");
        reloaded!.Status.ShouldBe(OrderStatus.Shipped);
    }

    [Fact]
    public async Task shipping_an_order_twice_returns_400()
    {
        var id = await PlaceConfirmedOrder();

        await Host.Scenario(x => x.Post.Url($"/orders/{id}/ship"));

        await Host.Scenario(x =>
        {
            x.Post.Url($"/orders/{id}/ship");
            x.StatusCodeShouldBe(400);
        });
    }

    [Fact]
    public async Task shipping_an_unknown_order_returns_404()
    {
        await Host.Scenario(x =>
        {
            x.Post.Url($"/orders/{Guid.NewGuid()}/ship");
            x.StatusCodeShouldBe(404);
        });
    }

    private async Task<Guid> PlaceConfirmedOrder()
    {
        var (_, result) = await TrackedHttpCall(x => x.Post.Json(ValidOrder).ToUrl("/orders"));
        var created = await result.ReadAsJsonAsync<OrderCreationResponse>();
        return created!.Id;
    }
}
