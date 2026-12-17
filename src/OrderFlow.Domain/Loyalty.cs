namespace OrderFlow.Domain;

/// <summary>Parameters of the loyalty policy (kit/LOYALTY_POLICY.md).</summary>
public sealed class LoyaltyRules
{
    public decimal PointsStep { get; init; } = 10m;
    public int VipMultiplier { get; init; } = 2;
    public int MaxPoints { get; init; } = 500;
}
