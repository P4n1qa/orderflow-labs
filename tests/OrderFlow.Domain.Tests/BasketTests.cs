using FluentAssertions;
using OrderFlow.Domain;

namespace OrderFlow.Domain.Tests;

/// <summary>The contract of the basket: one test per precondition, postconditions through observable state.</summary>
public class BasketTests
{
    private static readonly Product Stapler = new() { Id = 6, Name = "Stapler", Price = 12.90m };
    private static readonly Product Lamp = new() { Id = 8, Name = "Desk lamp", Price = 45.00m };

    // ---- preconditions of Add

    [Fact]
    public void Adding_no_product_is_refused()
    {
        var basket = new Basket();

        var act = () => basket.Add(null!, 1);

        act.Should().Throw<ArgumentNullException>().WithParameterName("product");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Adding_less_than_one_item_is_refused(int quantity)
    {
        var basket = new Basket();

        var act = () => basket.Add(Stapler, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
    }

    [Fact]
    public void Adding_a_product_with_a_negative_price_is_refused_and_names_the_product()
    {
        var basket = new Basket();
        var glue = new Product { Id = 7, Name = "Glue", Price = -0.01m };

        var act = () => basket.Add(glue, 1);

        act.Should().Throw<ArgumentException>().WithParameterName("product").WithMessage("*Glue*");
    }

    [Fact]
    public void A_refused_add_leaves_the_basket_as_it_was()
    {
        var basket = new Basket();
        basket.Add(Stapler, 5);

        var act = () => basket.Add(Stapler, -3);

        act.Should().Throw<ArgumentOutOfRangeException>();
        basket.ItemCount.Should().Be(5, "a negative quantity must not shrink the line silently");
    }

    // ---- preconditions of ChangeQuantity

    [Fact]
    public void Changing_the_quantity_of_a_product_that_is_not_in_the_basket_is_refused()
    {
        var basket = new Basket();
        basket.Add(Stapler, 2);

        var act = () => basket.ChangeQuantity(99, 3);

        act.Should().Throw<ArgumentException>().WithParameterName("productId");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Changing_a_quantity_to_less_than_one_is_refused_rather_than_read_as_a_removal(int quantity)
    {
        var basket = new Basket();
        basket.Add(Stapler, 2);

        var act = () => basket.ChangeQuantity(Stapler.Id, quantity);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("quantity");
    }

    // ---- postconditions through observable state

    [Fact]
    public void Adding_the_same_product_twice_keeps_one_line_with_both_quantities()
    {
        var basket = new Basket();

        basket.Add(Stapler, 2);
        basket.Add(Stapler, 3);

        basket.Lines.Should().ContainSingle().Which.Quantity.Should().Be(5);
    }

    [Fact]
    public void The_item_count_and_the_subtotal_follow_the_lines()
    {
        var basket = new Basket();

        basket.Add(Stapler, 2);
        basket.Add(Lamp, 1);

        basket.ItemCount.Should().Be(3);
        basket.Subtotal.Should().Be(70.80m, "2 × 12.90 + 1 × 45.00");
    }

    [Fact]
    public void Changing_a_quantity_sets_it_and_keeps_the_other_lines()
    {
        var basket = new Basket();
        basket.Add(Stapler, 2);
        basket.Add(Lamp, 1);

        basket.ChangeQuantity(Stapler.Id, 7);

        basket.Lines.Should().HaveCount(2);
        basket.Lines.Single(l => l.ProductId == Stapler.Id).Quantity.Should().Be(7);
    }

    [Fact]
    public void A_removed_product_has_no_line_and_the_removal_says_so()
    {
        var basket = new Basket();
        basket.Add(Stapler, 2);
        basket.Add(Lamp, 1);

        bool removed = basket.Remove(Stapler.Id);

        removed.Should().BeTrue();
        basket.Lines.Should().ContainSingle().Which.ProductId.Should().Be(Lamp.Id);
    }

    [Fact]
    public void Removing_a_product_that_is_not_in_the_basket_changes_nothing_and_answers_false()
    {
        var basket = new Basket();
        basket.Add(Stapler, 2);

        bool removed = basket.Remove(99);

        removed.Should().BeFalse();
        basket.Lines.Should().ContainSingle();
    }
}
