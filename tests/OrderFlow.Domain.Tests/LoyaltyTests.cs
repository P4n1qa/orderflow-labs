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
}
