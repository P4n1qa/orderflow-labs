using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

// The unit tests of OrderService, release 1.5, rewritten in Laboratory Work 6: the store is a fake (the application's own
// database), the clock a stub the test controls, and the mail gateway, the only dependency the outside world sees, a spy.
// Assertions rest on state (orders and stock in the store), on output (totals, the promo decision) or on the one
// observable interaction: one confirmation to the customer that names the order.

public class OrderServiceTests
{
    private static readonly PricingRules Rules = new();
    private static readonly VariantOptions Variant = new();
    private static readonly DateTime T0 = new(2026, 3, 10, 9, 30, 0, DateTimeKind.Utc);

    private readonly InMemoryStore _db = InMemoryStore.WithDemoData();
    private readonly SpyEmailSender _mail = new();
    private readonly FixedClock _now = new(T0);

    private OrderService Service() => new(_db, _mail, _now, Variant, Rules, new StockGate());

    // ---- creating ----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task A_created_order_is_kept_in_the_store_as_a_draft_with_its_lines()
    {
        var order = await Service().CreateAsync(2, null, [(6, 1), (8, 2)], validateQuantity: true);

        var stored = await _db.GetOrderAsync(order.Id);
        stored.Should().NotBeNull("the store gave the order an id and keeps it");
        stored!.Status.Should().Be(OrderStatus.Draft);
        stored.CreatedAtUtc.Should().Be(T0);
        stored.Lines.Select(l => (l.ProductId, l.Quantity)).Should().Equal((6, 1), (8, 2));
    }

    [Fact]
    public async Task The_same_product_twice_ends_up_on_one_line()
    {
        var order = await Service().CreateAsync(2, null, [(6, 2), (6, 3)], validateQuantity: true);

        order.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public async Task A_customer_who_does_not_exist_cannot_order()
    {
        Func<Task> act = () => Service().CreateAsync(99, null, [(6, 1)], validateQuantity: true);

        await act.Should().ThrowAsync<NotFoundException>();
        _db.Orders.Should().BeEmpty();
    }

    [Fact]
    public async Task The_promo_code_is_kept_in_capitals_without_surrounding_spaces()
    {
        var order = await Service().CreateAsync(2, " welcome ", [(6, 1)], validateQuantity: true);

        (await _db.GetOrderAsync(order.Id))!.PromoCode.Should().Be("WELCOME");
    }

    [Fact]
    public async Task A_new_order_gets_its_number_from_the_date_the_time_and_two_digits()
    {
        var order = await Service().CreateAsync(2, null, [(6, 1)], validateQuantity: true);

        order.Number.Should().MatchRegex(@"^OF-20260310-093000\d{2}$", "OF- + date + - + time + two digits, from the clock");
    }

    [Fact]
    public async Task Adding_a_line_to_a_placed_order_is_refused_and_the_order_keeps_its_lines()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(order.Id);

        Func<Task> act = () => service.AddLineAsync(order.Id, 8, 1, validateQuantity: true);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Lines can only be added to a draft order.");
        (await _db.GetOrderAsync(order.Id))!.Lines.Should().ContainSingle().Which.ProductId.Should().Be(6);
    }

    // ---- placing -----------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Placing_a_draft_marks_it_placed_at_the_time_of_the_clock()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 2)], validateQuantity: true);
        _now.UtcNow = T0.AddMinutes(3);

        await service.PlaceAsync(order.Id);

        var stored = (await _db.GetOrderAsync(order.Id))!;
        stored.Status.Should().Be(OrderStatus.Placed);
        stored.PlacedAtUtc.Should().Be(T0.AddMinutes(3));
    }

    [Fact]
    public async Task Placing_reduces_the_stock_and_confirms_to_the_customer()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 2)], validateQuantity: true);

        await service.PlaceAsync(order.Id);

        _db.Product(6).Stock.Should().Be(38, "40 in stock, 2 placed");
        _mail.ShouldHaveSentOneMessageTo("bob@example.com").AboutOrder(order.Number);
    }

    [Fact]
    public async Task Placing_more_than_the_stock_is_refused_and_changes_nothing()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(7, 3)], validateQuantity: true);

        Func<Task> act = () => service.PlaceAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("Not enough stock for Laptop stand: 2 available.");
        _db.Product(7).Stock.Should().Be(2);
        (await _db.GetOrderAsync(order.Id))!.Status.Should().Be(OrderStatus.Draft);
        _mail.ShouldHaveSentNothing();
    }

    [Fact]
    public async Task A_draft_can_still_be_placed_exactly_thirty_days_after_it_was_created()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        _now.UtcNow = T0.AddDays(30);

        await service.PlaceAsync(order.Id);

        (await _db.GetOrderAsync(order.Id))!.Status.Should().Be(OrderStatus.Placed, "it expires after thirty days, not on the thirtieth");
    }

    [Fact]
    public async Task A_draft_cannot_be_placed_thirty_days_and_one_second_after_it_was_created()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        _now.UtcNow = T0.AddDays(30).AddSeconds(1);

        Func<Task> act = () => service.PlaceAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("*expired*");
        (await _db.GetOrderAsync(order.Id))!.Status.Should().Be(OrderStatus.Draft);
    }

    // ---- paying, shipping, cancelling -------------------------------------------------------------------------------

    private static readonly (int ProductId, int Quantity)[] Example1 = [(12, 2), (10, 1), (6, 1), (1, 1)];   // subtotal 1,200.00

    [Fact]
    public async Task Paying_a_first_order_with_the_code_issues_the_invoice_with_both_discounts()
    {
        var service = Service();
        var order = await service.CreateAsync(2, "WELCOME", Example1, validateQuantity: true);
        await service.PlaceAsync(order.Id);
        _now.UtcNow = T0.AddHours(2);

        await service.PayAsync(order.Id);

        var invoice = (await _db.GetOrderAsync(order.Id))!.Invoice!;
        invoice.Number.Should().Be("INV-" + order.Number[3..]);
        invoice.Discount.Should().Be(180.00m, "10 % for the band and 5 % for the code on a first order");
        invoice.Total.Should().Be(1284.00m);
        invoice.IssuedAtUtc.Should().Be(T0.AddHours(2));
    }

    [Fact]
    public async Task Paying_a_later_order_with_the_code_issues_the_invoice_with_the_band_discount_only()
    {
        var service = Service();
        var earlier = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(earlier.Id);
        _now.UtcNow = T0.AddHours(1);
        var order = await service.CreateAsync(2, "WELCOME", Example1, validateQuantity: true);
        await service.PlaceAsync(order.Id);

        await service.PayAsync(order.Id);

        var invoice = (await _db.GetOrderAsync(order.Id))!.Invoice!;
        invoice.Discount.Should().Be(120.00m, "10 % for the band; the code needs a first order");
        invoice.Total.Should().Be(1356.00m);
    }

    [Fact]
    public async Task Shipping_a_paid_order_stamps_the_time_from_the_clock()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(order.Id);
        await service.PayAsync(order.Id);
        _now.UtcNow = T0.AddHours(5);

        await service.ShipAsync(order.Id);

        var stored = (await _db.GetOrderAsync(order.Id))!;
        stored.Status.Should().Be(OrderStatus.Shipped);
        stored.ShippedAtUtc.Should().Be(T0.AddHours(5));
    }

    [Fact]
    public async Task Cancelling_a_placed_order_restores_the_stock()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 2)], validateQuantity: true);
        await service.PlaceAsync(order.Id);

        await service.CancelAsync(order.Id);

        (await _db.GetOrderAsync(order.Id))!.Status.Should().Be(OrderStatus.Cancelled);
        _db.Product(6).Stock.Should().Be(40, "the two staplers go back to stock");
    }

    [Fact]
    public async Task A_shipped_order_cannot_be_cancelled()
    {
        var service = Service();
        var order = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(order.Id);
        await service.PayAsync(order.Id);
        await service.ShipAsync(order.Id);

        Func<Task> act = () => service.CancelAsync(order.Id);

        await act.Should().ThrowAsync<DomainException>().WithMessage("A shipped order cannot be cancelled.");
        (await _db.GetOrderAsync(order.Id))!.Status.Should().Be(OrderStatus.Shipped);
    }

    // ---- totals and the promo code -----------------------------------------------------------------------------------

    [Fact]
    public async Task Totals_take_the_tier_from_the_store_when_the_order_carries_no_customer()
    {
        var order = new Order { Id = 11, CustomerId = 1, Status = OrderStatus.Draft,
            Lines = { new OrderLine { ProductId = 12, ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
                      new OrderLine { ProductId = 10, ProductName = "Office chair", UnitPrice = 189.00m, Quantity = 1 },
                      new OrderLine { ProductId = 6, ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
                      new OrderLine { ProductId = 1, ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 } } };

        var totals = await Service().TotalsAsync(order);

        totals.Discount.Should().Be(180.00m, "alice is a VIP: 15 % over the threshold");
    }

    [Fact]
    public async Task The_code_counts_on_a_customers_first_order()
    {
        var service = Service();
        var order = await service.CreateAsync(2, "WELCOME", [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(order.Id);

        bool applies = await service.PromoAppliesAsync(order);

        applies.Should().BeTrue();
    }

    [Fact]
    public async Task The_code_does_not_count_when_an_earlier_order_was_placed()
    {
        var service = Service();
        var earlier = await service.CreateAsync(2, null, [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(earlier.Id);
        _now.UtcNow = T0.AddHours(1);
        var order = await service.CreateAsync(2, "WELCOME", [(6, 1)], validateQuantity: true);
        await service.PlaceAsync(order.Id);

        bool applies = await service.PromoAppliesAsync(order);

        applies.Should().BeFalse();
    }
}
