using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Loyalty points (kit/LOYALTY_POLICY.md) with the variant 9 parameters: S = 40.00, V = 2, C = 1000.</summary>
public class LoyaltyTests
{
    private static Quote WithNet(decimal net) => new(net, 0m, net, 1, 50m, 0m, net + 50m);

    [Fact]
    public void The_empty_quote_earns_no_points()
    {
        var empty = default(Quote);

        int points = Loyalty.PointsFor(empty, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void One_full_step_of_net_earns_one_point()
    {
        var quote = WithNet(40.00m);

        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(1, "S = 40.00 of net earns one point");
    }

    [Fact]
    public void Every_full_step_earns_a_point_and_the_remainder_earns_nothing()
    {
        var quote = WithNet(1_234.56m);

        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(30, "1,234.56 / 40.00 = 30 full steps; the remaining 34.56 earns nothing");
    }

    [Fact]
    public void Less_than_one_step_earns_nothing()
    {
        var quote = WithNet(39.99m);

        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(0);
    }

    [Fact]
    public void A_VIP_earns_the_points_times_the_multiplier()
    {
        var quote = WithNet(1_234.56m);

        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: false, Policy.Loyalty);

        points.Should().Be(60, "30 full steps × V = 2");
    }

    [Fact]
    public void An_order_on_which_the_promo_code_counted_earns_no_points()
    {
        var quote = WithNet(1_234.56m);

        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: true, Policy.Loyalty);

        points.Should().Be(0, "L3: one benefit at a time");
    }

    [Fact]
    public void The_points_of_one_order_are_capped()
    {
        var quote = WithNet(50_000.00m);

        int points = Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        points.Should().Be(1000, "1,250 full steps, capped at C = 1000");
    }

    [Fact]
    public void The_cap_applies_after_the_VIP_multiplier()
    {
        var quote = WithNet(24_000.00m);

        int points = Loyalty.PointsFor(quote, CustomerTier.VIP, promoApplied: false, Policy.Loyalty);

        points.Should().Be(1000, "600 full steps × 2 = 1,200, capped at 1000; capping before the multiplier would give 1,200");
    }

    [Fact]
    public void A_negative_net_amount_is_an_error_of_the_caller()
    {
        var quote = WithNet(-0.01m);

        var act = () => Loyalty.PointsFor(quote, CustomerTier.Regular, promoApplied: false, Policy.Loyalty);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quote");
    }

    // The four examples of kit/LOYALTY_POLICY.md, with the home-market defaults S = 10.00, V = 2, C = 500.
    [Theory]
    [InlineData("1020.00", CustomerTier.Regular, true, 0)]     // example 1: the code earned its rate
    [InlineData("1080.00", CustomerTier.Regular, false, 108)]  // the same order without the code
    [InlineData("4171.36", CustomerTier.VIP, false, 500)]      // example 2: 417 × 2 = 834, capped at 500
    [InlineData("12.90", CustomerTier.Regular, false, 1)]      // a stapler: one full step
    public void The_examples_of_the_policy_hold_with_the_default_rules(string net, CustomerTier tier, bool promoApplied, int expected)
    {
        var quote = WithNet(decimal.Parse(net, System.Globalization.CultureInfo.InvariantCulture));

        int points = Loyalty.PointsFor(quote, tier, promoApplied, new LoyaltyRules());

        points.Should().Be(expected);
    }
}
