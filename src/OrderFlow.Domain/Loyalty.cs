namespace OrderFlow.Domain;

/// <summary>Parameters of the loyalty policy (kit/LOYALTY_POLICY.md).</summary>
public sealed class LoyaltyRules
{
    /// <summary>The amount of net value that earns one point.</summary>
    public decimal PointsStep { get; init; } = 10m;

    /// <summary>How many times the points a VIP customer earns.</summary>
    public int VipMultiplier { get; init; } = 2;

    /// <summary>The most points one order can earn; applies after the multiplier.</summary>
    public int MaxPoints { get; init; } = 500;
}

/// <summary>The loyalty points an order would earn (release 1.4).</summary>
public static class Loyalty
{
    /// <summary>The points of a quote: one per full PointsStep of net (L1), times VipMultiplier for a VIP (L2),
    /// none when the promo code earned its rate (L3), at most MaxPoints (L4).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The net amount of the quote is negative (L5).</exception>
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quote.Net, nameof(quote));
        if (promoApplied)
            return 0;                                                       // L3
        int steps = (int)Math.Floor(quote.Net / rules.PointsStep);         // L1
        int multiplier = tier == CustomerTier.VIP ? rules.VipMultiplier : 1; // L2
        return Math.Min(steps * multiplier, rules.MaxPoints);              // L4
    }
}
