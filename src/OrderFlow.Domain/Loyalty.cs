namespace OrderFlow.Domain;

/// <summary>Parameters of the loyalty policy (kit/LOYALTY_POLICY.md).</summary>
public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}

/// <summary>The loyalty points an order would earn (release 1.4).</summary>
public static class Loyalty
{
    public static int PointsFor(Quote quote, CustomerTier tier, bool promoApplied, LoyaltyRules rules)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quote.Net, nameof(quote));
        if (promoApplied)
            return 0;
        int steps = (int)Math.Floor(quote.Net / rules.PointsStep);
        int multiplier = tier == CustomerTier.VIP ? rules.VipMultiplier : 1;
        return Math.Min(steps * multiplier, rules.MaxPoints);
    }
}
