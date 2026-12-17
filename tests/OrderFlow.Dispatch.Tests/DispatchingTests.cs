using OrderFlow.Domain;
using static OrderFlow.Dispatch.Tests.Policy;

namespace OrderFlow.Dispatch.Tests;

/// <summary>D2–D6 as pure functions: no store, no HTTP, no system clock.</summary>
public class DispatchingTests
{
    public DispatchingTests() => AssumeVariant9();

    [Theory]
    [InlineData(19, 1)]
    [InlineData(20, 1)]
    [InlineData(21, 2)]
    [InlineData(40, 2)]
    [InlineData(41, 3)]
    public void D2_parcels_are_items_over_twenty_rounded_up(int items, int parcels) =>
        Dispatching.Parcels(items, Rules).Should().Be(parcels);

    [Theory]
    [InlineData("2000.00", "standard")]
    [InlineData("2000.01", "express")]
    public void D3_a_regular_customer_travels_express_only_over_E(string total, string expected) =>
        Dispatching.ServiceLevel(CustomerTier.Regular, decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), Rules)
            .Should().Be(expected);

    [Theory]
    [InlineData("0")]
    [InlineData("10.00")]
    [InlineData("2000.00")]
    public void D3_a_VIP_travels_express_at_any_total(string total) =>
        Dispatching.ServiceLevel(CustomerTier.VIP, decimal.Parse(total, System.Globalization.CultureInfo.InvariantCulture), Rules)
            .Should().Be("express");

    [Fact]
    public void D4_on_a_business_day_one_second_before_H_is_collected_the_same_day() =>
        Dispatching.CollectionDay(At(Wed, 14, 59, 59), Rules).Should().Be(Wed);

    [Fact]
    public void D4_on_a_business_day_at_H_is_collected_the_next_business_day() =>
        Dispatching.CollectionDay(At(Wed, 15), Rules).Should().Be(Thu);

    [Fact]
    public void D4_on_a_Friday_at_H_is_collected_on_Monday() =>
        Dispatching.CollectionDay(At(Fri, 15), Rules).Should().Be(NextMon);

    public static TheoryData<DateOnly> WeekendDays => new() { Sat, Sun };

    [Theory]
    [MemberData(nameof(WeekendDays))]
    public void D4_on_a_weekend_morning_is_collected_on_Monday(DateOnly weekendDay) =>
        Dispatching.CollectionDay(At(weekendDay, 8), Rules).Should().Be(NextMon);

    [Theory]
    [InlineData("standard", false, 2)]
    [InlineData("express", false, 1)]
    [InlineData("standard", true, 4)]
    [InlineData("express", true, 3)]
    public void D5_transit_days(string service, bool international, int days) =>
        Dispatching.TransitDays(service, international, Rules).Should().Be(days);

    [Theory]
    [InlineData("Ukraine", false)]
    [InlineData("ukraine", false)]
    [InlineData("Poland", true)]
    public void D5_international_is_any_country_but_Ukraine(string country, bool international) =>
        Dispatching.IsInternational(country, Rules).Should().Be(international);

    [Fact]
    public void Business_days_skip_the_weekend()
    {
        BusinessDays.Add(Fri, 1).Should().Be(NextMon);
        BusinessDays.Add(Fri, 2).Should().Be(NextTue, "D6: collected on a Friday with two days of transit is promised for the Tuesday");
        BusinessDays.Add(Thu, 2).Should().Be(NextMon);
        BusinessDays.Next(Sat).Should().Be(NextMon);
        BusinessDays.Add(Wed, 0).Should().Be(Wed);
    }

    [Fact]
    public void Plan_regular_21_items_before_cut_off_on_Monday() =>
        Dispatching.Plan(Build.Order(Build.Bob(), items: 21, total: 500m), At(Mon, 10), Rules)
            .Should().Be(new DispatchPlan(2, "standard", Mon, Wed));

    [Fact]
    public void Plan_VIP_at_the_cut_off_hour_on_Monday() =>
        Dispatching.Plan(Build.Order(Build.Alice(), items: 5, total: 300m), At(Mon, 15), Rules)
            .Should().Be(new DispatchPlan(1, "express", Tue, Wed));

    [Fact]
    public void Plan_standard_abroad_on_Monday_morning() =>
        Dispatching.Plan(Build.Order(Build.Abroad(), items: 3, total: 100m), At(Mon, 8), Rules)
            .Should().Be(new DispatchPlan(1, "standard", Mon, Fri));
}
