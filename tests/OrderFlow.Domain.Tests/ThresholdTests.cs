using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>R1: whether a subtotal of exactly 1,000.00 earns the discount is decided by PricingRules.ThresholdInclusive.</summary>
public class ThresholdTests
{
    private static List<OrderLine> OrderOfExactly1000() => new()
    {
        new OrderLine { ProductName = "Standing desk", UnitPrice = 499.00m, Quantity = 2 },
        new OrderLine { ProductName = "Rubber band", UnitPrice = 0.20m, Quantity = 10 },
    };

    [Theory]
    [InlineData(false, 0.00)]
    [InlineData(true, 0.10)]
    public void A_regular_subtotal_of_exactly_1000_is_discounted_only_when_the_threshold_is_inclusive(bool inclusive, double expectedRate)
    {
        var rules = new PricingRules { ThresholdInclusive = inclusive };

        var rate = Pricing.DiscountRate(1000.00m, CustomerTier.Regular, promoApplies: false, rules);

        rate.Should().Be((decimal)expectedRate, "1000.00 is \"over 1,000\" only if the threshold counts itself");
    }

    [Fact]
    public void With_an_inclusive_threshold_an_order_of_exactly_1000_gets_100_off()
    {
        var lines = OrderOfExactly1000();
        var rules = new PricingRules { ThresholdInclusive = true };

        var totals = Pricing.Calculate(lines, CustomerTier.Regular, promoApplies: false, rules);

        totals.Should().Be(new OrderTotals(Subtotal: 1000.00m, Discount: 100.00m, Shipping: 50m, Net: 900.00m, Vat: 190.00m, Total: 1140.00m),
            "10 % of 1000 = 100; VAT = 20 % of (900 + 50) = 190; total = 900 + 50 + 190");
    }

    [Fact]
    public void With_the_default_rules_an_order_of_exactly_1000_gets_no_discount()
    {
        var lines = OrderOfExactly1000();
        var rules = new PricingRules();

        var totals = Pricing.Calculate(lines, CustomerTier.Regular, promoApplies: false, rules);

        totals.Should().Be(new OrderTotals(Subtotal: 1000.00m, Discount: 0m, Shipping: 50m, Net: 1000.00m, Vat: 210.00m, Total: 1260.00m),
            "the default threshold is exclusive; VAT = 20 % of (1000 + 50) = 210");
    }
}
