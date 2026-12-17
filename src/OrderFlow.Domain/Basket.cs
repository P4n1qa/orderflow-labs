using System.Diagnostics;

namespace OrderFlow.Domain;

/// <summary>
/// The lines of an intended order, as the quote operation collects them before the quote is computed (release 1.4).
/// A product appears on one line; adding it again adds to that line's quantity. The quote page follows in the next release.
/// </summary>
/// <remarks>
/// Invariants, true between any two calls: (I1) at most one line per product; (I2) every line has a quantity of at least 1;
/// (I3) every line has a unit price that is not negative, so the subtotal is never negative.
/// The upper limit of a line, MaxQuantity, belongs to the quote policy and is checked by the quote engine, not here.
/// </remarks>
public sealed class Basket
{
    private readonly List<OrderLine> _lines = new();

    /// <summary>The lines, one per product, in the order the products were first added.</summary>
    public IReadOnlyList<OrderLine> Lines => _lines;

    /// <summary>The number of items over all lines.</summary>
    public int ItemCount => _lines.Sum(l => l.Quantity);

    /// <summary>The sum of unit price × quantity over the lines.</summary>
    public decimal Subtotal => _lines.Sum(l => l.UnitPrice * l.Quantity);

    /// <summary>Adds a quantity of a product. A product already in the basket gets the quantity added to its line.</summary>
    /// <param name="product">Required: not null, with a price that is not negative.</param>
    /// <param name="quantity">Required: at least 1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="product"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is less than 1.</exception>
    /// <exception cref="ArgumentException">The product's price is negative.</exception>
    /// <remarks>Ensures: the product is on exactly one line; the basket holds <paramref name="quantity"/> more items than before.</remarks>
    public void Add(Product product, int quantity)
    {
        ArgumentNullException.ThrowIfNull(product);
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        if (product.Price < 0m)
            throw new ArgumentException($"The price of {product.Name} cannot be negative.", nameof(product));
        int itemsBefore = ItemCount;

        var line = _lines.FirstOrDefault(l => l.ProductId == product.Id);
        if (line is null)
            _lines.Add(new OrderLine
            {
                ProductId = product.Id, Product = product, ProductName = product.Name, UnitPrice = product.Price, Quantity = quantity,
            });
        else
            line.Quantity += quantity;

        Debug.Assert(_lines.Count(l => l.ProductId == product.Id) == 1, "Add: the product is on exactly one line");
        Debug.Assert(ItemCount == itemsBefore + quantity, "Add: the item count grew by the quantity");
        CheckInvariant();
    }

    /// <summary>Sets the quantity on a product's line.</summary>
    /// <param name="productId">Required: a product that is in the basket.</param>
    /// <param name="quantity">Required: at least 1. Zero is refused, not read as a removal: use <see cref="Remove"/>.</param>
    /// <exception cref="ArgumentException">The product is not in the basket.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="quantity"/> is less than 1.</exception>
    /// <remarks>Ensures: the product's line has exactly <paramref name="quantity"/>; the number of lines is unchanged.</remarks>
    public void ChangeQuantity(int productId, int quantity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(quantity, 1);
        var line = _lines.FirstOrDefault(l => l.ProductId == productId)
                   ?? throw new ArgumentException($"Product {productId} is not in the basket.", nameof(productId));
        int linesBefore = _lines.Count;

        line.Quantity = quantity;

        Debug.Assert(_lines.Single(l => l.ProductId == productId).Quantity == quantity, "ChangeQuantity: the line has the new quantity");
        Debug.Assert(_lines.Count == linesBefore, "ChangeQuantity: no line added or removed");
        CheckInvariant();
    }

    /// <summary>Takes a product's line out of the basket.</summary>
    /// <param name="productId">Any product id. A product that is not in the basket is not an error.</param>
    /// <returns>True when a line was removed; false when the product was not in the basket.</returns>
    /// <remarks>Ensures: no line holds the product; the number of lines dropped by one exactly when the result is true.</remarks>
    public bool Remove(int productId)
    {
        int linesBefore = _lines.Count;

        bool removed = _lines.RemoveAll(l => l.ProductId == productId) > 0;

        Debug.Assert(_lines.All(l => l.ProductId != productId), "Remove: the product is gone");
        Debug.Assert(_lines.Count == linesBefore - (removed ? 1 : 0), "Remove: at most one line removed");
        CheckInvariant();
        return removed;
    }

    /// <summary>The quote of the basket under the given policy, for a customer of the given tier.</summary>
    public Quote QuoteFor(CustomerTier tier, string? promoCode, bool isFirstOrder, QuoteRules rules) =>
        Quoting.Calculate(_lines, tier, promoCode, isFirstOrder, rules);

    [Conditional("DEBUG")]
    private void CheckInvariant()
    {
        Debug.Assert(_lines.Select(l => l.ProductId).Distinct().Count() == _lines.Count, "I1: at most one line per product");
        Debug.Assert(_lines.All(l => l.Quantity >= 1), "I2: every line has a quantity of at least 1");
        Debug.Assert(_lines.All(l => l.UnitPrice >= 0m), "I3: no line has a negative unit price");
    }
}
