using FluentAssertions;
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

    /// <summary>The standard order priced for each tier, with and without WELCOME. OrderLine and OrderTotals are
    /// objects, not compile-time constants, so they cannot appear in an attribute; the rows live here.</summary>
    public static TheoryData<CustomerTier, bool, OrderTotals> StandardOrderTotals => new()
    {
        { CustomerTier.Regular, false, new OrderTotals(1200.00m, 120.00m, 50m, 1080.00m, 226.00m, 1356.00m) },
        { CustomerTier.VIP,     false, new OrderTotals(1200.00m, 180.00m, 50m, 1020.00m, 214.00m, 1284.00m) },
        { CustomerTier.VIP,     true,  new OrderTotals(1200.00m, 240.00m, 50m,  960.00m, 202.00m, 1212.00m) },
    };

    [Theory]
    [MemberData(nameof(StandardOrderTotals))]
    public void The_standard_order_of_1200_is_priced_by_tier_and_welcome_code(CustomerTier tier, bool welcome, OrderTotals expected)
    {
        var lines = StandardOrder();
        var rules = new PricingRules();

        var totals = Pricing.Calculate(lines, tier, welcome, rules);

        totals.Should().Be(expected, "discount = rate x 1200, net = 1200 - discount, shipping 50 (net under 2000), VAT = 20 % of (net + 50)");
    }

    [Theory]
    [InlineData(CustomerTier.Regular, 999.99, 0.00)]
    [InlineData(CustomerTier.Regular, 1000.00, 0.00)]
    [InlineData(CustomerTier.Regular, 1000.01, 0.10)]
    [InlineData(CustomerTier.Regular, 5000.00, 0.10)]
    [InlineData(CustomerTier.VIP, 999.99, 0.00)]
    [InlineData(CustomerTier.VIP, 1000.00, 0.00)]
    [InlineData(CustomerTier.VIP, 1000.01, 0.15)]
    [InlineData(CustomerTier.VIP, 5000.00, 0.15)]
    public void The_discount_rate_depends_on_the_tier_and_starts_one_cent_above_1000(CustomerTier tier, double subtotal, double expectedRate)
    {
        var rules = new PricingRules();

        var rate = Pricing.DiscountRate((decimal)subtotal, tier, promoApplies: false, rules);

        rate.Should().Be((decimal)expectedRate, "the tier rate applies only to a subtotal strictly over 1,000.00");
    }

    [Fact]
    public void A_VIP_with_the_welcome_code_gets_a_20_percent_rate_over_the_threshold()
    {
        var rules = new PricingRules();

        var rate = Pricing.DiscountRate(1200m, CustomerTier.VIP, promoApplies: true, rules);

        rate.Should().Be(0.20m, "the VIP rate 15 % plus the WELCOME rate 5 %");
    }

    [Theory]
    [InlineData(0.00, 0)]
    [InlineData(100.00, 50)]
    [InlineData(1500.00, 50)]
    [InlineData(2000.00, 50)]
    [InlineData(2000.01, 0)]
    [InlineData(3000.00, 0)]
    public void Shipping_is_a_flat_50_up_to_2000_and_free_from_one_cent_above(double amount, double expectedShipping)
    {
        var rules = new PricingRules();

        var shipping = Pricing.ShippingFor((decimal)amount, rules);

        shipping.Should().Be((decimal)expectedShipping, "shipping is free only for an amount strictly over 2,000.00 and nothing is charged for an empty amount");
    }

    [Fact]
    public void Adding_a_paper_clip_to_the_standard_order_raises_the_subtotal_by_10_cents()
    {
        var lines = StandardOrder();
        lines.Add(new OrderLine { ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = 1 });

        var subtotal = Pricing.Subtotal(lines);

        subtotal.Should().Be(1200.10m, "the added paper clip costs 0.10");
    }
}
