using OrderFlow.Domain;
using static OrderFlow.Dispatch.Tests.Policy;

namespace OrderFlow.Dispatch.Tests;

/// <summary>D1 on the order: CanDispatch (the verdict) and Dispatch (the act, with the verdict as its pre-condition).</summary>
public class OrderDispatchTests
{
    private static readonly DispatchPlan Plan = new(2, "standard", Mon, Wed);

    [Theory]
    [InlineData(OrderStatus.Draft, "Only a paid order can be dispatched.")]
    [InlineData(OrderStatus.Placed, "Only a paid order can be dispatched.")]
    [InlineData(OrderStatus.Shipped, "The order has already been shipped.")]
    [InlineData(OrderStatus.Cancelled, "A cancelled order cannot be dispatched.")]
    public void CanDispatch_refuses_every_status_but_paid(OrderStatus status, string reason) =>
        Build.Order(Build.Bob(), status: status).CanDispatch().Should().Be(reason);

    [Fact]
    public void CanDispatch_accepts_a_paid_order() =>
        Build.Order(Build.Bob()).CanDispatch().Should().BeNull();

    [Fact]
    public void CanDispatch_refuses_a_paid_order_that_already_has_a_consignment()
    {
        var order = Build.Order(Build.Bob());
        order.Shipment = new Shipment { TrackingNumber = "NP-1" };

        order.CanDispatch().Should().Be("The order has already been dispatched.");
    }

    [Fact]
    public void Dispatch_on_a_paid_order_records_the_consignment_and_ships_the_order()
    {
        var order = Build.Order(Build.Bob());
        var at = At(Mon, 10);

        var shipment = order.Dispatch(Plan, "NP-000042", at);

        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(at);
        order.Shipment.Should().BeSameAs(shipment);
        shipment.Should().BeEquivalentTo(new
        {
            OrderId = 7, TrackingNumber = "NP-000042", Parcels = 2, ServiceLevel = "standard",
            DispatchedAtUtc = at, PromisedDeliveryDate = Wed,
        });
    }

    [Fact]
    public void Dispatch_on_a_draft_is_refused_and_changes_nothing()
    {
        var order = Build.Order(Build.Bob(), status: OrderStatus.Draft);

        var act = () => order.Dispatch(Plan, "NP-000042", At(Mon, 10));

        act.Should().Throw<DomainException>().WithMessage("Only a paid order can be dispatched.");
        order.Status.Should().Be(OrderStatus.Draft);
        order.ShippedAtUtc.Should().BeNull();
        order.Shipment.Should().BeNull();
    }
}
