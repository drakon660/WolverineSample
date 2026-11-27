using Alba;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using WolverineSample.Api.Data;
using WolverineSample.Api.Email;
using WolverineSample.Api.Orders;

namespace WolverineSample.Tests;

public class OutboxTests(AppFixture fixture) : IntegrationContext(fixture)
{
    private FakeEmailSender EmailSender => Host.Services.GetRequiredService<FakeEmailSender>();

    // Unique per test, because the fake email server and the database are shared by all tests.
    private static PlaceOrder NewOrder()
    {
        return new PlaceOrder($"customer-{Guid.NewGuid():N}", [new OrderLine("WIDGET-1", 1)]);
    }

    [Fact]
    public async Task confirming_an_order_saves_it_and_sends_the_email()
    {
        var command = NewOrder();

        var (tracked, result) = await TrackedHttpCall(x =>
        {
            x.Post.Json(command).ToUrl("/orders");
            x.StatusCodeShouldBe(201);
        });

        var created = await result.ReadAsJsonAsync<OrderCreationResponse>();

        tracked.Executed.SingleMessage<OrderPlaced>().OrderId.ShouldBe(created!.Id);
        EmailSender.Sent.Count(x => x.To == command.Customer).ShouldBe(1);
        (await LoadOrder(created.Id))!.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task a_temporarily_failing_email_server_is_retried_then_the_order_is_confirmed()
    {
        var command = NewOrder();
        EmailSender.FailNextSends(2);

        var (tracked, result) = await TrackedHttpCall(x =>
        {
            x.Post.Json(command).ToUrl("/orders");
            x.StatusCodeShouldBe(201);
        }, assertNoExceptions: false);

        var created = await result.ReadAsJsonAsync<OrderCreationResponse>();

        // Two failures, then the third attempt delivers exactly one email and replies OrderNotificationSent.
        EmailSender.Sent.Count(x => x.To == command.Customer).ShouldBe(1);
        tracked.Executed.MessagesOf<SendOrderNotificationV2>().Count().ShouldBe(3);
        tracked.Executed.SingleMessage<OrderNotificationSent>().OrderId.ShouldBe(created!.Id);
        (await LoadOrder(created!.Id))!.Status.ShouldBe(OrderStatus.Confirmed);
    }

    [Fact]
    public async Task when_the_email_cannot_be_sent_the_order_is_not_confirmed()
    {
        var command = NewOrder() with { Customer = FakeEmailSender.AlwaysFailsRecipient };

        var (tracked, result) = await TrackedHttpCall(x =>
        {
            x.Post.Json(command).ToUrl("/orders");
            x.StatusCodeShouldBe(201);
        }, assertNoExceptions: false);

        var created = await result.ReadAsJsonAsync<OrderCreationResponse>();

        // Every send failed; the last attempt replied OrderNotificationFailed instead of throwing.
        tracked.Executed.MessagesOf<SendOrderNotificationV2>().Count().ShouldBe(SendOrderNotificationHandler.MaxAttempts);
        tracked.Executed.SingleMessage<OrderNotificationFailed>().OrderId.ShouldBe(created!.Id);
        EmailSender.Sent.ShouldNotContain(x => x.To == command.Customer);
        (await LoadOrder(created!.Id))!.Status.ShouldBe(OrderStatus.ConfirmationFailed);
    }

    [Fact]
    public async Task when_the_database_save_fails_no_order_is_stored_and_no_email_is_sent()
    {
        // SQL Server rejects it: Customer is nvarchar(100).
        var command = NewOrder() with { Customer = new string('x', 150) };

        var (tracked, _) = await TrackedHttpCall(x =>
        {
            x.Post.Json(command).ToUrl("/orders");
            x.StatusCodeShouldBe(500);
        }, assertNoExceptions: false);

        // The order insert and the OrderPlaced outbox row were in one transaction; both rolled back.
        tracked.Executed.MessagesOf<OrderPlaced>().ShouldBeEmpty();
        EmailSender.Sent.ShouldNotContain(x => x.To == command.Customer);

        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        (await db.Orders.AnyAsync(x => x.Customer == command.Customer)).ShouldBeFalse();
    }

    private async Task<Order?> LoadOrder(Guid id)
    {
        await using var scope = Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrdersDbContext>();
        return await db.Orders.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    }
}
