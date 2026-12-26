using System.Threading.Channels;
using OrderTracker.Models.Orders;

namespace OrderTracker.Services.Orders;

public sealed class OrderBroadcaster(ILogger<OrderBroadcaster> logger)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, HashSet<Channel<Order>>> _subscribers = new();

    public int GetSubscriberCount(string orderId)
    {
        lock (_gate)
        {
            return _subscribers.TryGetValue(orderId, out var subscribers) ? subscribers.Count : 0;
        }
    }

    public OrderSubscription Subscribe(string orderId)
    {
        var channel = Channel.CreateBounded<Order>(new BoundedChannelOptions(64)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

        lock (_gate)
        {
            if (!_subscribers.TryGetValue(orderId, out var subscribers))
            {
                subscribers = new HashSet<Channel<Order>>();
                _subscribers.Add(orderId, subscribers);
            }

            subscribers.Add(channel);
            logger.LogInformation("Order {OrderId} stream opened. Subscribers: {SubscriberCount}", orderId, subscribers.Count);
        }

        return new OrderSubscription(channel.Reader, () => Unsubscribe(orderId, channel));
    }

    public void Publish(Order order)
    {
        lock (_gate)
        {
            if (_subscribers.TryGetValue(order.Id, out var subscribers))
            {
                foreach (var channel in subscribers)
                {
                    channel.Writer.TryWrite(order);
                }
            }
        }
    }

    private void Unsubscribe(string orderId, Channel<Order> channel)
    {
        lock (_gate)
        {
            var subscribers = _subscribers[orderId];
            subscribers.Remove(channel);
            channel.Writer.TryComplete();
            logger.LogInformation("Order {OrderId} stream closed. Subscribers: {SubscriberCount}", orderId, subscribers.Count);

            if (subscribers.Count == 0)
            {
                _subscribers.Remove(orderId);
            }
        }
    }
}
