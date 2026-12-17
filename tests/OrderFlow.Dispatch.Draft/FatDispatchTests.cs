using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrderFlow.Application;
using OrderFlow.Application.Tests;
using OrderFlow.Domain;
using OrderFlow.Infrastructure;

namespace OrderFlow.Dispatch.Draft;

/// <summary>Lab 7, task 1.3: the one test the fat DispatchService allows.</summary>
public class FatDispatchTests
{
    private sealed class CannedCarrier : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent("""{"trackingNumber":"NP-FAKE-000001","reference":"x"}""", Encoding.UTF8, "application/json"),
            });
    }

    [Fact]
    public async Task Dispatching_paid_order_2_ships_it_and_mails_the_tracking_number()
    {
        var path = Path.Combine(Path.GetTempPath(), $"orderflow-draft-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<OrderFlowDbContext>().UseSqlite($"Data Source={path}").Options;
        await using var db = new OrderFlowDbContext(options);
        db.Database.EnsureCreated();
        SeedData.EnsureSeeded(db, new PricingRules());
        var carrier = new HttpClient(new CannedCarrier()) { BaseAddress = new Uri("http://carrier.test/") };
        var email = new SpyEmailSender();
        var sut = new DispatchService(db, carrier, email, VariantOptions.FromEnvironment().DispatchRules);

        var shipment = await sut.DispatchAsync(2);

        var order = await db.Orders.SingleAsync(o => o.Id == 2);
        order.Status.Should().Be(OrderStatus.Shipped);
        shipment.TrackingNumber.Should().Be("NP-FAKE-000001");
        email.ShouldHaveSentOneMessageTo("bob@example.com");
        email.Sent.Single().Body.Should().Contain("NP-FAKE-000001");
        // shipment.PromisedDeliveryDate: no assertion possible, it depends on DateTime.UtcNow inside the class.
    }
}
