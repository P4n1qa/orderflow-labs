using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>
/// One theory over the five schemes: every scheme, given an amount the base contract allows, must keep the base
/// postcondition: the VAT is never negative and never more than the taxable amount.
/// </summary>
public class VatSchemeContractTests
{
    public static TheoryData<VatScheme, decimal> SchemesAndAllowedAmounts()
    {
        var data = new TheoryData<VatScheme, decimal>();
        VatScheme[] schemes = [new StandardVat(), new ReducedVat(), new ReverseChargeVat(), new ExportVat(), new AllowanceVat()];
        decimal[] amounts = [0m, 1_250.00m, 25_000.00m];   // zero, a typical amount, a large one over 10,000
        foreach (var scheme in schemes)
            foreach (var amount in amounts)
                data.Add(scheme, amount);
        return data;
    }

    [Theory]
    [MemberData(nameof(SchemesAndAllowedAmounts))]
    public void Every_scheme_keeps_the_base_postcondition(VatScheme scheme, decimal taxable)
    {
        var act = () => scheme.VatFor(taxable);

        act.Should().NotThrow("the base class accepts any taxable amount that is not negative");
        scheme.VatFor(taxable).Should().BeInRange(0m, taxable, "{0}: the VAT is never negative and never more than the taxable amount", scheme.Name);
    }
}
