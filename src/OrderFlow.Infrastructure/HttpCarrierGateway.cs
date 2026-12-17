using System.Net.Http.Json;
using OrderFlow.Application;

namespace OrderFlow.Infrastructure;

/// <summary>The adapter of the carrier port: the only class that knows the carrier's wire format.</summary>
public sealed class HttpCarrierGateway(HttpClient http) : ICarrierGateway
{
    private sealed record BookingRequest(string Reference, int Parcels, string Service, string Name, string Address);
    private sealed record BookingResponse(string TrackingNumber, string Reference);

    public async Task<CarrierBooking> BookAsync(CarrierConsignment c, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("consignments",
            new BookingRequest(c.Reference, c.Parcels, c.ServiceLevel, c.RecipientName, c.RecipientAddress), ct);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<BookingResponse>(ct)
                   ?? throw new InvalidOperationException("The carrier returned no booking.");
        return new CarrierBooking(body.TrackingNumber, body.Reference);
    }
}
