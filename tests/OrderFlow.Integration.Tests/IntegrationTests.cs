using Microsoft.EntityFrameworkCore;
using OrderFlow.Application;
using OrderFlow.Application.Tests;
using OrderFlow.Domain;
using OrderFlow.Infrastructure;

namespace OrderFlow.Integration.Tests;

/// <summary>Every class that touches the database file runs in this collection, one test at a time.</summary>
[CollectionDefinition("Database", DisableParallelization = true)]
public sealed class DatabaseCollection;

/// <summary>
/// The base of the integration suite: a real SQLite file (the engine OrderFlow ships on), the schema created once per process,
/// reference data (catalogue, customers, accounts) seeded when the catalogue is empty, ordinary data deleted at the start of
/// every test. The carrier, the unmanaged dependency, is a spy; the clock belongs to the test.
/// </summary>
public abstract class IntegrationTests
{
    /// <summary>The suite's own database file: the same path on every run.</summary>
    public static readonly string DatabasePath = Path.Combine(Path.GetTempPath(), "orderflow-lab7-integration.db");

    protected static readonly VariantOptions Variant = VariantOptions.FromEnvironment();
    protected static readonly PricingRules Pricing = new() { ThresholdInclusive = Variant.DiscountThresholdInclusive };
    protected static readonly DispatchRules Rules = Variant.DispatchRules;

    private static readonly DbContextOptions<OrderFlowDbContext> Options =
        new DbContextOptionsBuilder<OrderFlowDbContext>().UseSqlite($"Data Source={DatabasePath}").Options;

    private static readonly Lazy<bool> Schema = new(() =>
    {
        using var db = new OrderFlowDbContext(Options);
        db.Database.EnsureCreated();
        if (!db.Products.Any())
        {
            SeedData.EnsureSeeded(db, Pricing, Variant.InvoiceRounding);
            DeleteOrdinaryData(db);         // the seed brings demo orders too; the suite starts from reference data only
        }
        return true;
    });

    /// <summary>Monday 14 December 2026, 10:00 UTC: before H on a business day.</summary>
    protected static readonly DateTime Monday10 = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    protected readonly CarrierSpy Carrier = new();
    protected readonly SpyEmailSender Email = new();
    protected readonly FixedClock Clock = new(Monday10);

    protected IntegrationTests()
    {
        _ = Schema.Value;
        using var db = Context();
        DeleteOrdinaryData(db);
    }

    /// <summary>The deletion script: ordinary data only, children first; catalogue, customers and accounts stay.</summary>
    protected static void DeleteOrdinaryData(OrderFlowDbContext db) =>
        db.Database.ExecuteSqlRaw("DELETE FROM Shipments; DELETE FROM OrderLines; DELETE FROM Invoices; DELETE FROM Orders;");

    protected static OrderFlowDbContext Context() => new(Options);

    // ---- Object Mother -------------------------------------------------------------------------------------------

    protected const int Bob = 2;

    /// <summary>Writes an order in its own context and returns its id.</summary>
    protected static int CreateOrder(OrderStatus status = OrderStatus.Paid, int customerId = Bob, DateTime? paidAtUtc = null,
        DateTime? createdAtUtc = null, params (string Sku, int Quantity)[] lines)
    {
        using var db = Context();
        var customer = db.Customers.Single(c => c.Id == customerId);
        var created = createdAtUtc ?? new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
        var order = new Order
        {
            Number = $"OF-IT-{Guid.NewGuid():N}"[..20],
            CustomerId = customer.Id,
            Status = status,
            CreatedAtUtc = created,
            PlacedAtUtc = status >= OrderStatus.Placed ? created.AddMinutes(3) : null,
        };
        foreach (var (sku, qty) in lines.Length == 0 ? [("FUR-204", 1)] : lines)
        {
            var p = db.Products.Single(x => x.Sku == sku);
            order.Lines.Add(new OrderLine { ProductId = p.Id, ProductName = p.Name, UnitPrice = p.Price, Quantity = qty });
        }
        if (status is OrderStatus.Paid or OrderStatus.Shipped)
        {
            order.PaidAtUtc = paidAtUtc ?? created.AddHours(2);
            var t = OrderFlow.Domain.Pricing.Calculate(order.Lines, customer.Tier, false, Pricing);
            order.Invoice = new Invoice { Number = "INV-" + order.Number[3..], IssuedAtUtc = order.PaidAtUtc.Value, Total = t.Total,
                Subtotal = t.Subtotal, Discount = t.Discount, Shipping = t.Shipping, Net = t.Net, Vat = t.Vat };
        }
        if (status == OrderStatus.Shipped)
            order.ShippedAtUtc = order.PaidAtUtc!.Value.AddDays(1);
        db.Orders.Add(order);
        db.SaveChanges();
        return order.Id;
    }

    // ---- Act ------------------------------------------------------------------------------------------------------

    /// <summary>Builds the controller over a fresh context and the real store, and runs <paramref name="act"/>.</summary>
    protected async Task<T> Execute<T>(Func<DispatchService, Task<T>> act)
    {
        await using var db = Context();
        var sut = new DispatchService(new EfStore(db, Pricing, Variant), Carrier, Email, Clock, Rules);
        return await act(sut);
    }

    // ---- Assert ---------------------------------------------------------------------------------------------------

    /// <summary>Reads the order back through the store the controller uses, in a fresh context.</summary>
    protected static async Task<Order> QueryOrder(int id)
    {
        await using var db = Context();
        return await new EfStore(db, Pricing, Variant).GetOrderAsync(id) ?? throw new InvalidOperationException($"No order {id}.");
    }

    protected static int CountShipments(int orderId)
    {
        using var db = Context();
        return db.Shipments.Count(s => s.OrderId == orderId);
    }
}

/// <summary>Assertions on the data, written as extension methods.</summary>
public static class OrderAssertions
{
    public static Order ShouldBeShipped(this Order order, DateTime at)
    {
        order.Status.Should().Be(OrderStatus.Shipped);
        order.ShippedAtUtc.Should().Be(at);
        return order;
    }

    public static Order WithConsignment(this Order order, string tracking, int parcels, string service, DateOnly promised)
    {
        order.Shipment.Should().NotBeNull("a dispatched order carries its consignment");
        order.Shipment!.Should().BeEquivalentTo(new { TrackingNumber = tracking, Parcels = parcels, ServiceLevel = service,
            PromisedDeliveryDate = promised });
        return order;
    }
}
