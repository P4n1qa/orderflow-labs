namespace OrderFlow.Domain;

/// <summary>The decisions of a dispatch (kit/DISPATCH_POLICY.md, D2–D6), compared as one value.</summary>
public readonly record struct DispatchPlan(int Parcels, string ServiceLevel, DateOnly CollectionDay, DateOnly PromisedDeliveryDate);

/// <summary>Monday to Friday arithmetic.</summary>
public static class BusinessDays
{
    public static bool IsBusinessDay(DateOnly day) => day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    public static DateOnly Next(DateOnly day)
    {
        do day = day.AddDays(1);
        while (!IsBusinessDay(day));
        return day;
    }

    /// <summary>The business day <paramref name="days"/> business days after <paramref name="day"/>.</summary>
    public static DateOnly Add(DateOnly day, int days)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        for (int i = 0; i < days; i++)
            day = Next(day);
        return day;
    }
}

/// <summary>The dispatch policy as pure functions of the order, the time and the rules. No collaborators.</summary>
public static class Dispatching
{
    public const string Standard = "standard";
    public const string Express = "express";

    /// <summary>D2: ⌈items / P⌉.</summary>
    public static int Parcels(int items, DispatchRules rules) => (items + rules.ParcelSize - 1) / rules.ParcelSize;

    public static int Parcels(Order order, DispatchRules rules) => Parcels(order.Lines.Sum(l => l.Quantity), rules);

    /// <summary>D3: express for a VIP or an invoice total over E.</summary>
    public static string ServiceLevel(CustomerTier tier, decimal invoiceTotal, DispatchRules rules) =>
        tier == CustomerTier.VIP || invoiceTotal > rules.ExpressThreshold ? Express : Standard;

    /// <summary>D5: the customer's country is not the home country.</summary>
    public static bool IsInternational(string country, DispatchRules rules) =>
        !string.Equals(country, rules.HomeCountry, StringComparison.OrdinalIgnoreCase);

    /// <summary>D4: the same business day before H:00 UTC, otherwise the next business day.</summary>
    public static DateOnly CollectionDay(DateTime nowUtc, DispatchRules rules)
    {
        var today = DateOnly.FromDateTime(nowUtc);
        return BusinessDays.IsBusinessDay(today) && nowUtc.Hour < rules.CutOffHour ? today : BusinessDays.Next(today);
    }

    /// <summary>D5: 2 standard, 1 express, plus X abroad.</summary>
    public static int TransitDays(string serviceLevel, bool international, DispatchRules rules) =>
        (serviceLevel == Express ? rules.ExpressTransitDays : rules.StandardTransitDays)
        + (international ? rules.InternationalExtraDays : 0);

    /// <summary>D2–D6 for one order at one moment.</summary>
    public static DispatchPlan Plan(Order order, DateTime nowUtc, DispatchRules rules)
    {
        var customer = order.Customer ?? throw new ArgumentException("The order's customer is not loaded.", nameof(order));
        var service = ServiceLevel(customer.Tier, order.Invoice?.Total ?? 0m, rules);
        var collection = CollectionDay(nowUtc, rules);
        var transit = TransitDays(service, IsInternational(customer.Country, rules), rules);
        return new DispatchPlan(Parcels(order, rules), service, collection, BusinessDays.Add(collection, transit));
    }
}
