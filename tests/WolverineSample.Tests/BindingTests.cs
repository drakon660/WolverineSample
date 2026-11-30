using Alba;
using Shouldly;
using WolverineSample.Api.Data;
using WolverineSample.Api.Orders;

namespace WolverineSample.Tests;

public class BindingTests(AppFixture fixture) : IntegrationContext(fixture)
{
    [Fact]
    public async Task status_binds_from_the_query_string()
    {
        var orders = await Host.GetAsJson<List<OrderResponse>>("/orders?status=Shipped");

        orders.ShouldNotBeEmpty();
        orders.ShouldAllBe(x => x.Status == OrderStatus.Shipped);
        orders.ShouldContain(x => x.Id == SeedData.ShippedOrderId);
    }

    [Fact]
    public async Task max_results_binds_from_a_header()
    {
        var result = await Host.Scenario(x =>
        {
            x.Get.Url("/orders");
            x.WithRequestHeader("x-max-results", "1");
        });

        (await result.ReadAsJsonAsync<List<OrderResponse>>())!.Count.ShouldBe(1);
    }

    [Fact]
    public async Task as_parameters_binds_route_query_and_header_into_one_record()
    {
        var customer = $"binding-{Guid.NewGuid():N}";
        for (var i = 0; i < 3; i++)
        {
            await TrackedHttpCall(x => x.Post.Json(new PlaceOrder(customer, [new OrderLine("WIDGET-1", 1)])).ToUrl("/orders"));
        }

        var result = await Host.Scenario(x =>
        {
            x.Get.Url($"/customers/{customer}/orders?page=2&pageSize=2");
            x.WithRequestHeader("x-caller", "backoffice");
        });

        var response = await result.ReadAsJsonAsync<CustomerOrdersResponse>();
        response!.Customer.ShouldBe(customer);
        response.Page.ShouldBe(2);
        response.PageSize.ShouldBe(2);
        response.Caller.ShouldBe("backoffice");
        response.Orders.ShouldHaveSingleItem().Customer.ShouldBe(customer);
    }

    [Fact]
    public async Task missing_query_and_header_values_use_the_defaults()
    {
        var response = await Host.GetAsJson<CustomerOrdersResponse>($"/customers/nobody-{Guid.NewGuid():N}/orders");

        response!.Page.ShouldBe(1);
        response.PageSize.ShouldBe(10);
        response.Caller.ShouldBeNull();
        response.Orders.ShouldBeEmpty();
    }
}
