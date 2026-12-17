using OrderFlow.Domain;

namespace OrderFlow.Application.Tests;

/// <summary>
/// A fake of the store: the application's own database, which no other system reads, kept in three lists.
/// Two behaviours follow EfStore because the tests depend on them: Add gives the order an id, as the database does on
/// saving, and CountPlacedOrdersAsync applies EfStore's four conditions.
/// </summary>
public sealed class InMemoryStore : IOrderFlowStore
{
    public List<Product> Products { get; } = new();
    public List<Customer> Customers { get; } = new();
    public List<Order> Orders { get; } = new();
    private int _nextOrderId = 1;

    /// <summary>Two customers and six products with the ids, prices and stock of the demo catalogue.</summary>
    public static InMemoryStore WithDemoData()
    {
        var store = new InMemoryStore();
        store.Customers.Add(new Customer { Id = 1, Name = "Alice Koval", Email = "alice@example.com", Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine", Tier = CustomerTier.VIP });
        store.Customers.Add(new Customer { Id = 2, Name = "Bob Melnyk", Email = "bob@example.com", Address = "Svobody Ave 10", City = "Lviv", Country = "Ukraine", Tier = CustomerTier.Regular });
        store.Products.Add(new Product { Id = 1, Sku = "STA-001", Name = "Paper clip", Price = 0.10m, Stock = 500 });
        store.Products.Add(new Product { Id = 6, Sku = "OFF-101", Name = "Stapler", Price = 12.90m, Stock = 40 });
        store.Products.Add(new Product { Id = 7, Sku = "OFF-102", Name = "Laptop stand", Price = 39.90m, Stock = 2 });
        store.Products.Add(new Product { Id = 8, Sku = "OFF-103", Name = "Desk lamp", Price = 45.00m, Stock = 25 });
        store.Products.Add(new Product { Id = 10, Sku = "FUR-202", Name = "Office chair", Price = 189.00m, Stock = 15 });
        store.Products.Add(new Product { Id = 12, Sku = "FUR-204", Name = "Standing desk", Price = 499.00m, Stock = 10 });
        return store;
    }

    public Product Product(int id) => Products.Single(p => p.Id == id);

    public Task<List<Product>> SearchProductsAsync(string? q, CancellationToken ct = default) =>
        Task.FromResult(Products
            .Where(p => string.IsNullOrWhiteSpace(q)
                        || p.Name.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase)
                        || p.Sku.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Id).ToList());

    public Task<Product?> GetProductAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Products.FirstOrDefault(p => p.Id == id));

    public Task<List<Customer>> GetCustomersAsync(CancellationToken ct = default) =>
        Task.FromResult(Customers.OrderBy(c => c.Id).ToList());

    public Task<Customer?> GetCustomerAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Customers.FirstOrDefault(c => c.Id == id));

    public Task<Order?> GetOrderAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Orders.FirstOrDefault(o => o.Id == id));

    public Task<(List<Order> Items, int Total)> SearchOrdersAsync(
        int? customerId, string? q, bool caseSensitive, int page, int pageSize, CancellationToken ct = default)
    {
        var comparison = caseSensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
        var matching = Orders
            .Where(o => customerId is null || o.CustomerId == customerId)
            .Where(o => string.IsNullOrWhiteSpace(q)
                        || o.Number.Contains(q.Trim(), comparison)
                        || (o.Customer?.Name.Contains(q.Trim(), comparison) ?? false))
            .OrderByDescending(o => o.CreatedAtUtc).ThenByDescending(o => o.Id).ToList();
        return Task.FromResult((matching.Skip((page - 1) * pageSize).Take(pageSize).ToList(), matching.Count));
    }

    public Task<int> CountPlacedOrdersAsync(int customerId, int excludingOrderId, DateTime placedBeforeUtc, CancellationToken ct = default) =>
        Task.FromResult(Orders.Count(o => o.CustomerId == customerId && o.Id != excludingOrderId
                                          && o.PlacedAtUtc != null && o.PlacedAtUtc < placedBeforeUtc
                                          && o.Status != OrderStatus.Cancelled));

    public void Add(Order order)
    {
        order.Id = _nextOrderId++;
        Orders.Add(order);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    public Task ResetAsync(CancellationToken ct = default)
    {
        Orders.Clear();
        _nextOrderId = 1;
        return Task.CompletedTask;
    }

    /// <summary>EfStore's query: paid orders, oldest payment first, then by id.</summary>
    public Task<List<Order>> OrdersAwaitingDispatchAsync(CancellationToken ct = default) =>
        Task.FromResult(Orders.Where(o => o.Status == OrderStatus.Paid).OrderBy(o => o.PaidAtUtc).ThenBy(o => o.Id).ToList());
}

/// <summary>A spy on the mail gateway: the one dependency whose effect the outside world sees, the customer's mailbox.</summary>
public sealed class SpyEmailSender : IEmailSender
{
    public sealed record Message(string To, string Subject, string Body);

    public List<Message> Sent { get; } = new();

    public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        Sent.Add(new Message(to, subject, body));
        return Task.CompletedTask;
    }

    public SpyEmailSender ShouldHaveSentOneMessageTo(string address)
    {
        Sent.Should().ContainSingle("one confirmation per placed order").Which.To.Should().Be(address);
        return this;
    }

    public SpyEmailSender AboutOrder(string number)
    {
        Sent.Single().Body.Should().Contain(number, "the confirmation names the order");
        return this;
    }

    public void ShouldHaveSentNothing() => Sent.Should().BeEmpty();
}

/// <summary>A clock the test controls.</summary>
public sealed class FixedClock(DateTime utcNow) : IClock
{
    public DateTime UtcNow { get; set; } = utcNow;
}
