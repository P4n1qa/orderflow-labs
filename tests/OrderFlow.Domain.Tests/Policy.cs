using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>The policy parameters of variant 9.</summary>
public static class Policy
{
    public static int Number => 9;

    /// <summary>Quote policy: PromoMinimum M = 250.00, ParcelSize P = 15, FreeShippingThreshold F = 2,500.00.</summary>
    public static QuoteRules Rules => new() { PromoMinimum = 250m, ParcelSize = 15, FreeShippingThreshold = 2500m };

    /// <summary>Loyalty policy: PointsStep S = 40.00, VipMultiplier V = 2, MaxPoints C = 1000.</summary>
    public static LoyaltyRules Loyalty => LoyaltyFor(Number);

    public static LoyaltyRules LoyaltyFor(int n) => new()
    {
        PointsStep = new[] { 10m, 20m, 25m, 40m, 50m }[(n - 1) % 5],
        VipMultiplier = new[] { 2, 3 }[(n - 1) % 2],
        MaxPoints = new[] { 300, 500, 1000 }[(n - 1) % 3],
    };
}
