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
    private (int Count, TaskCompletionSource Signal)? _waiter;

    private static TaskCompletionSource Open()
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        tcs.SetResult();
        return tcs;
    }

    public IReadOnlyList<CarrierConsignment> Booked { get { lock (_lock) return _booked.ToList(); } }

    public int Held { get { lock (_lock) return _held; } }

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
        lock (_lock)
        {
            _held++;
            if (_waiter is { } w && _held >= w.Count) w.Signal.TrySetResult();
        }
        await _gate.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
        lock (_lock) _held--;
        return new CarrierBooking($"NP-IT-{n:D6}", consignment.Reference);
    }

    /// <summary>Completes when <paramref name="count"/> bookings are held at the gate; no polling, no sleeping.</summary>
    public Task WaitUntilHeld(int count)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
        {
            if (_held >= count) return Task.CompletedTask;
            _waiter = (count, signal);
        }
        return signal.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}
