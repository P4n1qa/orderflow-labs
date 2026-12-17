using OrderFlow.Application;

namespace OrderFlow.Dispatch.Tests;

/// <summary>A hand-written spy on the carrier port: records the consignments and answers with a tracking number.</summary>
public sealed class CarrierSpy : ICarrierGateway
{
    public List<CarrierConsignment> Booked { get; } = new();

    public Task<CarrierBooking> BookAsync(CarrierConsignment consignment, CancellationToken ct = default)
    {
        Booked.Add(consignment);
        return Task.FromResult(new CarrierBooking($"NP-SPY-{Booked.Count:D6}", consignment.Reference));
    }
}
