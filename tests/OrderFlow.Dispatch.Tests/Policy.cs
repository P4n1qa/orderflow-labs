using OrderFlow.Application;
using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>
/// The dispatch policy of the installation under test, read from ORDERFLOW_VARIANT as the application reads it.
/// Variant 9: H = 15, E = 2,000.00, X = 2 (kit/DISPATCH_POLICY.md). The expected dates in the tests are written out
/// from the policy for these values; the guard below stops the suite from passing silently under another variant.
/// </summary>
public static class Policy
{
    public static DispatchRules Rules => VariantOptions.FromEnvironment().DispatchRules;

    public static int H => Rules.CutOffHour;
    public static decimal E => Rules.ExpressThreshold;

    public static void AssumeVariant9() =>
        (Rules.CutOffHour, Rules.ExpressThreshold, Rules.InternationalExtraDays).Should()
            .Be((15, 2000m, 2), "the expected dates are written for variant 9; run with ORDERFLOW_VARIANT=9");

    // A fixed week: Monday 14 December 2026 .. Sunday 20 December 2026.
    public static readonly DateOnly Mon = new(2026, 12, 14), Tue = new(2026, 12, 15), Wed = new(2026, 12, 16),
        Thu = new(2026, 12, 17), Fri = new(2026, 12, 18), Sat = new(2026, 12, 19), Sun = new(2026, 12, 20),
        NextMon = new(2026, 12, 21), NextTue = new(2026, 12, 22), NextWed = new(2026, 12, 23);

    public static DateTime At(DateOnly day, int hour, int minute = 0, int second = 0) =>
        day.ToDateTime(new TimeOnly(hour, minute, second), DateTimeKind.Utc);
}
