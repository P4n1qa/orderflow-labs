using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>
/// Pricing of an order with the default rules: 10 % (Regular) or 15 % (VIP) off a subtotal over 1,000,
/// WELCOME adds 5 %, shipping 50 unless the amount after discount is over 2,000, VAT 20 % of net plus shipping.
/// </summary>
public class PricingTests
{
    /// <summary>A fresh copy of the order most tests price: four lines, subtotal 1,200.00.</summary>
    private static List<OrderLine> StandardOrder() => new()
    {
        new OrderLine { ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
        new OrderLine { ProductName = "Office chair", UnitPrice = 189.00m, Quantity = 1 },
        new OrderLine { ProductName = "Stapler", UnitPrice = 12.90m, Quantity = 1 },
        new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 },
    };

    [Fact]
    public void A_regular_customer_gets_10_percent_off_an_order_of_1200()
    {
        var lines = StandardOrder();
        var rules = new PricingRules();

        var totals = Pricing.Calculate(lines, CustomerTier.Regular, promoApplies: false, rules);

        Assert.Equal(new OrderTotals(Subtotal: 1200.00m, Discount: 120.00m, Shipping: 50m, Net: 1080.00m, Vat: 226.00m, Total: 1356.00m), totals);
    }

    [Fact]
    public void A_VIP_customer_gets_15_percent_off_an_order_of_1200()
    {
        var lines = StandardOrder();
        var rules = new PricingRules();

        var totals = Pricing.Calculate(lines, CustomerTier.VIP, promoApplies: false, rules);

        Assert.Equal(new OrderTotals(Subtotal: 1200.00m, Discount: 180.00m, Shipping: 50m, Net: 1020.00m, Vat: 214.00m, Total: 1284.00m), totals);
    }

    [Fact]
    public void The_welcome_code_adds_5_percent_to_the_VIP_discount_on_an_order_of_1200()
    {
        var lines = StandardOrder();
        var rules = new PricingRules();

        var totals = Pricing.Calculate(lines, CustomerTier.VIP, promoApplies: true, rules);

        Assert.Equal(new OrderTotals(Subtotal: 1200.00m, Discount: 240.00m, Shipping: 50m, Net: 960.00m, Vat: 202.00m, Total: 1212.00m), totals);
    }

    [Fact]
    public void A_VIP_with_the_welcome_code_gets_a_20_percent_rate_over_the_threshold()
    {
        var rules = new PricingRules();

        var rate = Pricing.DiscountRate(1200m, CustomerTier.VIP, promoApplies: true, rules);

        Assert.Equal(0.20m, rate);
    }

    [Fact]
    public void Shipping_costs_a_flat_50_for_an_amount_of_1500()
    {
        var rules = new PricingRules();

        var shipping = Pricing.ShippingFor(1500m, rules);

        Assert.Equal(50m, shipping);
    }

    [Fact]
    public void Shipping_costs_a_flat_50_for_an_amount_of_100()
    {
        var rules = new PricingRules();

        var shipping = Pricing.ShippingFor(100m, rules);

        Assert.Equal(50m, shipping);
    }

    [Fact]
    public void Shipping_is_free_for_an_amount_of_2500()
    {
        var rules = new PricingRules();

        var shipping = Pricing.ShippingFor(2500m, rules);

        Assert.Equal(0m, shipping);
    }

    [Fact]
    public void Shipping_is_free_for_an_amount_of_3000()
    {
        var rules = new PricingRules();

        var shipping = Pricing.ShippingFor(3000m, rules);

        Assert.Equal(0m, shipping);
    }

    [Fact]
    public void Adding_a_paper_clip_to_the_standard_order_raises_the_subtotal_by_10_cents()
    {
        var lines = StandardOrder();
        lines.Add(new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 });

        var subtotal = Pricing.Subtotal(lines);

        Assert.Equal(1200.10m, subtotal);
    }
}
