using System.Threading.Channels;

namespace OrderTracker.Models.Orders;

public sealed class OrderSubscription(ChannelReader<Order> reader, Action unsubscribe) : IDisposable
{
    private Action? _unsubscribe = unsubscribe;

    public ChannelReader<Order> Reader { get; } = reader;

    public void Dispose() => Interlocked.Exchange(ref _unsubscribe, null)?.Invoke();
}
