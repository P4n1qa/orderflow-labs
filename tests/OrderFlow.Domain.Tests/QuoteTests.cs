using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>Tests designed from kit/QUOTE_POLICY.md (docs/quote_test_design.md). Case numbers T1… are in the comments.</summary>
public class QuoteTests
{
    private static OrderLine Line(string name, decimal unitPrice, int quantity) =>
        new() { ProductName = name, UnitPrice = unitPrice, Quantity = quantity };

    public static TheoryData<string, List<OrderLine>, CustomerTier, string?, bool, Quote> FullQuotes => new()
    {
        { "T1: order without lines: empty quote (loop 0 times)", new List<OrderLine>(), CustomerTier.Regular, null, false, new Quote(0m, 0m, 0m, 0, 0m, 0m, 0m) },
        { "T4: quantity 1: lowest valid quantity, on the boundary", new List<OrderLine> { Line("Stapler", 20.00m, 1) }, CustomerTier.Regular, null, false, new Quote(20.00m, 0.00m, 20.00m, 1, 50m, 14.00m, 84.00m) },
        { "T5: quantity 100: highest valid quantity, on the boundary", new List<OrderLine> { Line("Pencil", 2.00m, 100) }, CustomerTier.Regular, null, false, new Quote(200.00m, 0.00m, 200.00m, 7, 350m, 110.00m, 660.00m) },
        { "T8: policy example 1 with variant parameters (loop many times)", new List<OrderLine> { Line("Standing desk", 499.00m, 2), Line("Office chair", 189.00m, 1), Line("Stapler", 12.90m, 1), Line("Paper clip", 0.10m, 1) }, CustomerTier.Regular, "WELCOME", true, new Quote(1200.00m, 180.00m, 1020.00m, 1, 50m, 214.00m, 1284.00m) },
        { "T9: policy example 2 with variant parameters: 58 items -> 4 parcels of 15", new List<OrderLine> { Line("Desk lamp", 89.90m, 58) }, CustomerTier.VIP, null, false, new Quote(5214.20m, 1042.84m, 4171.36m, 4, 0m, 834.27m, 5005.63m) },
        { "T31: VIP, not first, 1200 with WELCOME: 15 % + 5 %", new List<OrderLine> { Line("Item", 1200.00m, 1) }, CustomerTier.VIP, "WELCOME", false, new Quote(1200.00m, 240.00m, 960.00m, 1, 50m, 202.00m, 1212.00m) },
        { "T32: Regular first order 300 with WELCOME: promo only, no band", new List<OrderLine> { Line("Item", 300.00m, 1) }, CustomerTier.Regular, "WELCOME", true, new Quote(300.00m, 15.00m, 285.00m, 1, 50m, 67.00m, 402.00m) },
        { "T33: half a cent in the discount rounds up: 10 % of 1000.05 = 100.005", new List<OrderLine> { Line("Item", 1000.05m, 1) }, CustomerTier.Regular, null, false, new Quote(1000.05m, 100.01m, 900.04m, 1, 50m, 190.01m, 1140.05m) },
        { "T34: half a cent in a VIP discount: 15 % of 1000.10 = 150.015", new List<OrderLine> { Line("Item", 1000.10m, 1) }, CustomerTier.VIP, null, false, new Quote(1000.10m, 150.02m, 850.08m, 1, 50m, 180.02m, 1080.10m) },
        { "T41: items of all lines are summed for parcels: 8 + 8 = 16 -> 2 parcels", new List<OrderLine> { Line("Pen", 1.00m, 8), Line("Pencil", 1.00m, 8) }, CustomerTier.Regular, null, false, new Quote(16.00m, 0.00m, 16.00m, 2, 100m, 23.20m, 139.20m) },
        { "T46: net exactly 2500.00 still pays shipping (2777.78 - 10 %)", new List<OrderLine> { Line("Item", 2777.78m, 1) }, CustomerTier.Regular, null, false, new Quote(2777.78m, 277.78m, 2500.00m, 1, 50m, 510.00m, 3060.00m) },
        { "T47: net 2500.01 ships free (2777.79 - 10 %)", new List<OrderLine> { Line("Item", 2777.79m, 1) }, CustomerTier.Regular, null, false, new Quote(2777.79m, 277.78m, 2500.01m, 1, 0m, 500.00m, 3000.01m) },
        { "T48: subtotal over 2500 but net under it pays shipping (2700 - 10 % = 2430)", new List<OrderLine> { Line("Item", 2700.00m, 1) }, CustomerTier.Regular, null, false, new Quote(2700.00m, 270.00m, 2430.00m, 1, 50m, 496.00m, 2976.00m) },
        { "T50: a free product still fills a parcel and pays shipping", new List<OrderLine> { Line("Sample", 0.00m, 5) }, CustomerTier.Regular, null, false, new Quote(0.00m, 0.00m, 0.00m, 1, 50m, 10.00m, 60.00m) },
        { "T51: experience: MaxQuantity is per line, two lines of 100 are valid", new List<OrderLine> { Line("Pen", 1.00m, 100), Line("Pencil", 1.00m, 100) }, CustomerTier.Regular, null, false, new Quote(200.00m, 0.00m, 200.00m, 14, 700m, 180.00m, 1080.00m) },
        { "T53: experience: VIP first order over 5000 with WELCOME: 15 + 5 + 5 = 25 %", new List<OrderLine> { Line("Item", 5000.01m, 1) }, CustomerTier.VIP, "WELCOME", true, new Quote(5000.01m, 1250.00m, 3750.01m, 1, 0m, 750.00m, 4500.01m) },
    };

    [Theory]
    [MemberData(nameof(FullQuotes))]
    public void A_quote_follows_the_policy(string @case, List<OrderLine> lines, CustomerTier tier, string? promoCode, bool isFirstOrder, Quote expected)
    {
        var rules = Policy.Rules;

        var quote = Quoting.Calculate(lines, tier, promoCode, isFirstOrder, rules);

        quote.Should().Be(expected, @case);
    }

    public static TheoryData<string, List<OrderLine>, string> InvalidOrders => new()
    {
        { "T2: quantity 0: just below the lowest valid quantity", new List<OrderLine> { Line("Stapler", 12.90m, 0) }, "Stapler" },
        { "T3: quantity 101: just above MaxQuantity", new List<OrderLine> { Line("Stapler", 12.90m, 101) }, "Stapler" },
        { "T6: negative quantity: exterior point", new List<OrderLine> { Line("Stapler", 12.90m, -1) }, "Stapler" },
        { "T7: one bad line among good ones invalidates the whole quote", new List<OrderLine> { Line("Pen", 1.00m, 5), Line("Office chair", 189.00m, 101) }, "Office chair" },
        { "T54 (coverage): a negative unit price is refused with the product named", new List<OrderLine> { Line("Glue", -0.01m, 1) }, "Glue" },
    };

    [Theory]
    [MemberData(nameof(InvalidOrders))]
    public void An_invalid_line_is_refused_with_the_product_named(string @case, List<OrderLine> lines, string badProduct)
    {
        var rules = Policy.Rules;

        var act = () => Quoting.Calculate(lines, CustomerTier.Regular, null, false, rules);

        act.Should().Throw<DomainException>(@case).WithMessage($"*{badProduct}*");
    }

    [Theory]
    [InlineData(CustomerTier.Regular, "999.99", "0")] // T10
    [InlineData(CustomerTier.Regular, "1000.00", "0")] // T11
    [InlineData(CustomerTier.Regular, "1000.01", "0.10")] // T12
    [InlineData(CustomerTier.Regular, "5000.00", "0.10")] // T13
    [InlineData(CustomerTier.Regular, "5000.01", "0.15")] // T14
    [InlineData(CustomerTier.VIP, "1000.00", "0")] // T15
    [InlineData(CustomerTier.VIP, "1000.01", "0.15")] // T16
    [InlineData(CustomerTier.VIP, "5000.00", "0.15")] // T17
    [InlineData(CustomerTier.VIP, "5000.01", "0.20")] // T18
    [InlineData(CustomerTier.VIP, "0.00", "0")] // T19
    public void The_volume_rate_starts_strictly_over_1000_and_5000_and_VIP_adds_5_points_only_with_a_band(CustomerTier tier, string subtotal, string expectedRate)
    {
        var rules = Policy.Rules;

        var rate = Quoting.VolumeRate(decimal.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture), tier, rules);

        rate.Should().Be(decimal.Parse(expectedRate, System.Globalization.CultureInfo.InvariantCulture), "bands: up to 1000 none, over 1000 10 %, over 5000 15 %; VIP +5 points when a band applies");
    }

    [Theory]
    [InlineData("WELCOME", "250.00", true, CustomerTier.Regular, true)] // T20
    [InlineData("WELCOME", "249.99", true, CustomerTier.Regular, false)] // T21
    [InlineData("welcome", "250.00", true, CustomerTier.Regular, true)] // T22
    [InlineData(" WELCOME ", "250.00", true, CustomerTier.Regular, true)] // T23
    [InlineData("WELCOM", "250.00", true, CustomerTier.Regular, false)] // T24
    [InlineData(null, "250.00", true, CustomerTier.Regular, false)] // T25
    [InlineData("", "250.00", true, CustomerTier.Regular, false)] // T26
    [InlineData("WELCOME", "1200.00", false, CustomerTier.Regular, false)] // T27
    [InlineData("WELCOME", "1200.00", false, CustomerTier.VIP, true)] // T28
    [InlineData("WELCOME", "249.99", true, CustomerTier.VIP, false)] // T29
    [InlineData("WEL COME", "1200.00", true, CustomerTier.Regular, false)] // T52
    public void The_promo_code_counts_when_it_matches_the_subtotal_is_at_least_250_and_the_order_is_first_or_VIP(string? code, string subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        var rules = Policy.Rules;

        var applies = Quoting.PromoApplies(code, decimal.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture), isFirstOrder, tier, rules);

        applies.Should().Be(expected, "M = 250.00 is included; case and surrounding spaces do not matter");
    }

    // Rewritten from Suite A (The_private_bonus_helper_gives_a_VIP_5_points): the same rule, read from the quote instead of a private helper.
    [Fact]
    public void A_VIP_in_a_volume_band_gets_5_more_points_of_discount_than_a_Regular_customer()
    {
        var rules = Policy.Rules;
        var lines = new List<OrderLine> { Line("Item", 1200.00m, 1) };

        var regular = Quoting.Calculate(lines, CustomerTier.Regular, null, false, rules);
        var vip = Quoting.Calculate(lines, CustomerTier.VIP, null, false, rules);

        regular.Discount.Should().Be(120.00m, "10 % of 1,200.00 in the band over 1,000");
        vip.Discount.Should().Be(180.00m, "the VIP bonus adds 5 points to the band rate: 15 % of 1,200.00");
    }

    // T55 (coverage): the engine refuses a missing list of lines instead of quoting it as empty.
    [Fact]
    public void A_missing_list_of_lines_is_a_programming_error_not_an_empty_order()
    {
        var rules = Policy.Rules;

        var act = () => Quoting.Calculate(null!, CustomerTier.Regular, null, false, rules);

        act.Should().Throw<ArgumentNullException>().WithParameterName("lines");
    }

    [Theory]
    [InlineData(0, 0)] // T35
    [InlineData(1, 1)] // T36
    [InlineData(15, 1)] // T37
    [InlineData(16, 2)] // T38
    [InlineData(30, 2)] // T39
    [InlineData(31, 3)] // T40
    public void Every_started_parcel_of_15_items_counts(int items, int expectedParcels)
    {
        var rules = Policy.Rules;

        var parcels = Quoting.Parcels(items, rules);

        parcels.Should().Be(expectedParcels, "P = 15 items fill one parcel, the 16th starts another");
    }

    [Theory]
    [InlineData("2500.00", 1, "50")] // T42
    [InlineData("2500.01", 1, "0")] // T43
    [InlineData("2500.00", 3, "150")] // T44
    [InlineData("0.00", 1, "50")] // T45
    public void Shipping_is_50_per_parcel_unless_the_net_is_strictly_over_2500(string net, int parcels, string expectedShipping)
    {
        var rules = Policy.Rules;

        var shipping = Quoting.ShippingFor(decimal.Parse(net, System.Globalization.CultureInfo.InvariantCulture), parcels, rules);

        shipping.Should().Be(decimal.Parse(expectedShipping, System.Globalization.CultureInfo.InvariantCulture), "F = 2500.00 is not \"over\"; shipping is ParcelRate x parcels");
    }
}
