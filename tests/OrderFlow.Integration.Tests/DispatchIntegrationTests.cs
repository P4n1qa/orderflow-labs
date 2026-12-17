using Microsoft.EntityFrameworkCore;
using OrderFlow.Domain;

namespace OrderFlow.Integration.Tests;

/// <summary>
/// The four scenarios only the database can prove (lab 7, task 4). Rejected: "a placed order is refused" — the controller
/// refuses it before any write, on a rule the unit suite already pins (OrderDispatchTests, DispatchServiceTests), and the
/// read it does is the happy path's read; an integration test would add a database round-trip and prove nothing new.
/// </summary>
[Collection("Database")]
public class DispatchIntegrationTests : IntegrationTests
{
    [Fact]
    public async Task Longest_happy_path_dispatches_a_paid_order_through_the_real_store()
    {
        var id = CreateOrder(OrderStatus.Paid, Bob, lines: [("STA-001", 21)]);

        await Execute(x => x.DispatchAsync(id));

        (await QueryOrder(id))
            .ShouldBeShipped(Monday10)
            .WithConsignment("NP-IT-000001", parcels: 2, service: "standard", promised: new DateOnly(2026, 12, 16));
        CountShipments(id).Should().Be(1);
        Carrier.Booked.Should().ContainSingle().Which.Parcels.Should().Be(2);
        Email.ShouldHaveSentOneMessageTo("bob@example.com");
        Email.Sent.Single().Body.Should().Contain("NP-IT-000001").And.Contain("2026-12-16");
    }

    [Fact]
    public async Task The_queue_reads_paid_orders_by_payment_time_not_by_creation()
    {
        var day = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
        CreateOrder(OrderStatus.Draft, createdAtUtc: day);
        CreateOrder(OrderStatus.Placed, createdAtUtc: day);
        var paidLater = CreateOrder(OrderStatus.Paid, createdAtUtc: day, paidAtUtc: day.AddDays(3));
        var paidEarlierCreatedLater = CreateOrder(OrderStatus.Paid, createdAtUtc: day.AddDays(1), paidAtUtc: day.AddDays(2));
        CreateOrder(OrderStatus.Shipped, createdAtUtc: day);

        var queue = await Execute(x => x.QueueAsync());

        queue.Select(o => o.Id).Should().Equal(paidEarlierCreatedLater, paidLater);
        queue.Should().OnlyContain(o => o.Customer != null && o.Lines.Count > 0 && o.Invoice != null);
    }

    [Fact]
    public void The_database_refuses_a_second_shipment_for_the_same_order()
    {
        var id = CreateOrder(OrderStatus.Paid);
        using (var db = Context())
        {
            db.Shipments.Add(new Shipment { OrderId = id, TrackingNumber = "NP-A", Parcels = 1, ServiceLevel = "standard" });
            db.SaveChanges();
        }

        using var second = Context();
        second.Shipments.Add(new Shipment { OrderId = id, TrackingNumber = "NP-B", Parcels = 1, ServiceLevel = "standard" });
        var act = () => second.SaveChanges();

        act.Should().Throw<DbUpdateException>().WithInnerException<Microsoft.Data.Sqlite.SqliteException>()
            .WithMessage("*UNIQUE constraint failed: Shipments.OrderId*");
        CountShipments(id).Should().Be(1);
    }

    [Fact]
    public async Task Two_dispatches_that_both_read_the_order_as_paid_ship_it_once()
    {
        var id = CreateOrder(OrderStatus.Paid);
        Carrier.HoldBookings();

        var first = Execute(x => x.DispatchAsync(id));
        var second = Execute(x => x.DispatchAsync(id));
        await Carrier.WaitUntilHeld(2);
        Carrier.ReleaseBookings();
        var outcomes = await Task.WhenAll(Settle(first), Settle(second));

        outcomes.Count(e => e is null).Should().Be(1, "exactly one dispatch succeeds");
        outcomes.Single(e => e is not null).Should().BeOfType<DomainException>()
            .Which.Message.Should().Be("The order has already been dispatched.");
        CountShipments(id).Should().Be(1);
        (await QueryOrder(id)).Status.Should().Be(OrderStatus.Shipped);
        Carrier.Booked.Should().HaveCount(2, "both dispatches asked the carrier before either wrote");
        Email.Sent.Should().ContainSingle();
    }

    private static async Task<Exception?> Settle(Task task)
    {
        try { await task; return null; }
        catch (Exception e) { return e; }
    }
}
