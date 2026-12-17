using OrderFlow.Domain;

namespace OrderFlow.Dispatch.Tests;

/// <summary>Test data: customers and orders built in memory.</summary>
public static class Build
{
    public static Customer Alice() => new() { Id = 1, Name = "Alice Koval", Email = "alice@example.com", Address = "Khreshchatyk St 22, apt 5", City = "Kyiv", Country = "Ukraine", Tier = CustomerTier.VIP };
    public static Customer Bob() => new() { Id = 2, Name = "Bob Melnyk", Email = "bob@example.com", Address = "Svobody Ave 10", City = "Lviv", Country = "Ukraine", Tier = CustomerTier.Regular };
    public static Customer Abroad() => new() { Id = 4, Name = "Jan Nowak", Email = "jan@example.com", Address = "Floriańska 3", City = "Kraków", Country = "Poland", Tier = CustomerTier.Regular };

    public static Order Order(Customer customer, int items = 1, decimal total = 100m, OrderStatus status = OrderStatus.Paid,
        int id = 7, DateTime? paidAtUtc = null) => new()
    {
        Id = id,
        Number = $"OF-20261201-1000{id:00}",
        CustomerId = customer.Id,
        Customer = customer,
        Status = status,
        PaidAtUtc = status == OrderStatus.Paid ? paidAtUtc ?? new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc) : null,
        Lines = { new OrderLine { ProductId = 1, ProductName = "Paper clip", UnitPrice = 0.10m, Quantity = items } },
        Invoice = status == OrderStatus.Paid ? new Invoice { Total = total } : null,
    };
}
