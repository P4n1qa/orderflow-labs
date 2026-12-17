using OrderFlow.Application;
using OrderFlow.Application.Tests;
using OrderFlow.Domain;
using static OrderFlow.Dispatch.Tests.Policy;

namespace OrderFlow.Dispatch.Tests;

/// <summary>The controller over the fake store, the carrier spy, the mail spy and a fixed clock.</summary>
public class DispatchServiceTests
{
    private readonly InMemoryStore _store = InMemoryStore.WithDemoData();
    private readonly CarrierSpy _carrier = new();
    private readonly SpyEmailSender _email = new();
    private readonly FixedClock _clock = new(At(Mon, 10));

    public DispatchServiceTests() => AssumeVariant9();

    private DispatchService Sut() => new(_store, _carrier, _email, _clock, Rules);

    private Order Add(Order order)
    {
        _store.Orders.Add(order);
        return order;
    }

    [Fact]
    public async Task A_paid_order_of_two_parcels_is_dispatched()
    {
        var order = Add(Build.Order(Build.Bob(), items: 30, total: 500m));

        await Sut().DispatchAsync(order.Id);

        var stored = _store.Orders.Single(o => o.Id == order.Id);
        stored.Status.Should().Be(OrderStatus.Shipped);
        stored.ShippedAtUtc.Should().Be(At(Mon, 10));
        stored.Shipment!.TrackingNumber.Should().Be("NP-SPY-000001");
        _carrier.Booked.Should().ContainSingle().Which.Should().Be(
            new CarrierConsignment(order.Number, 2, "standard", "Bob Melnyk", "Svobody Ave 10, Lviv, Ukraine"));
        _email.ShouldHaveSentOneMessageTo("bob@example.com");
        _email.Sent.Single().Body.Should().Contain("NP-SPY-000001").And.Contain("2026-12-16");
    }

    [Fact]
    public async Task An_unknown_order_is_not_found_and_the_carrier_is_not_asked()
    {
        var act = () => Sut().DispatchAsync(999);

        await act.Should().ThrowAsync<NotFoundException>();
        _carrier.Booked.Should().BeEmpty();
    }

    [Fact]
    public async Task A_placed_order_is_refused_before_the_carrier_is_asked()
    {
        var order = Add(Build.Order(Build.Bob(), status: OrderStatus.Placed));

        var act = () => Sut().DispatchAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Only a paid order can be dispatched.");
        _carrier.Booked.Should().BeEmpty();
        _email.ShouldHaveSentNothing();
    }

    [Fact]
    public async Task The_queue_is_the_paid_orders_oldest_payment_first()
    {
        Add(Build.Order(Build.Bob(), id: 1, paidAtUtc: At(Wed, 9)));
        Add(Build.Order(Build.Bob(), id: 2, status: OrderStatus.Placed));
        Add(Build.Order(Build.Alice(), id: 3, paidAtUtc: At(Mon, 9)));

        var queue = await Sut().QueueAsync();

        queue.Select(o => o.Id).Should().Equal(3, 1);
    }
}
