using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>
/// MC/DC for rule 4: the code earns its rate when A and B and (C or D).
/// A: the code matches; B: subtotal is at least M = 250.00; C: first order; D: VIP.
/// Rows are numbered as in the truth table of the report (A most significant, T before F).
/// Independence pairs used: A (2, 10), B (2, 6), C (2, 4), D (3, 4).
/// </summary>
public class PromoMcdcTests
{
    [Theory]
    [InlineData("WELCOME", "250.00", true, CustomerTier.Regular, true)]   // row 2:  A=T B=T C=T D=F -> T
    [InlineData("WELCOME", "250.00", false, CustomerTier.VIP, true)]      // row 3:  A=T B=T C=F D=T -> T
    [InlineData("WELCOME", "250.00", false, CustomerTier.Regular, false)] // row 4:  A=T B=T C=F D=F -> F
    [InlineData("WELCOME", "249.99", true, CustomerTier.Regular, false)]  // row 6:  A=T B=F C=T D=F -> F
    [InlineData("WELCOM", "250.00", true, CustomerTier.Regular, false)]   // row 10: A=F B=T C=T D=F -> F
    public void Each_condition_of_the_promo_rule_independently_decides_the_outcome(
        string code, string subtotal, bool isFirstOrder, CustomerTier tier, bool expected)
    {
        var rules = Policy.Rules;

        var applies = Quoting.PromoApplies(code, decimal.Parse(subtotal, System.Globalization.CultureInfo.InvariantCulture),
            isFirstOrder, tier, rules);

        applies.Should().Be(expected, "the promo applies exactly when A and B and (C or D)");
    }
}
