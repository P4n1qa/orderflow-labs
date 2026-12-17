using OrderFlow.Application;

namespace OrderFlow.Integration.Tests;

/// <summary>
/// A spy on the carrier with a gate: HoldBookings makes every BookAsync wait until ReleaseBookings, so a test can make two
/// dispatches both read the order as paid before either writes.
/// </summary>
public sealed class CarrierSpy : ICarrierGateway
{
    private readonly object _lock = new();
    private readonly List<CarrierConsignment> _booked = new();
    private TaskCompletionSource _gate = Open();
    private int _held;

    private static TaskCompletionSource Open()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }

    public IReadOnlyList<CarrierConsignment> Booked { get { lock (_lock) return _booked.ToList(); } }

    public int Held => Volatile.Read(ref _held);

    public void HoldBookings() => _gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ReleaseBookings() => _gate.TrySetResult();

    public async Task<CarrierBooking> BookAsync(CarrierConsignment consignment, CancellationToken ct = default)
    {
        int n;
        lock (_lock)
        {
            _booked.Add(consignment);
            n = _booked.Count;
        }
        Interlocked.Increment(ref _held);
        await _gate.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        Interlocked.Decrement(ref _held);
        return new CarrierBooking($"NP-IT-{n:D6}", consignment.Reference);
    }

    public async Task WaitUntilHeld(int count)
    {
        var deadline = Environment.TickCount64 + 10_000;
        while (Held < count)
        {
            if (Environment.TickCount64 > deadline) throw new TimeoutException($"Only {Held} of {count} bookings arrived.");
            await Task.Delay(5);
        }
    }
}
