using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using OrderTracker.Contracts.Grpc;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Models.Orders;
using DomainStatus = OrderTracker.Models.Orders.OrderStatus;
using ProtoStatus = OrderTracker.Contracts.Grpc.OrderStatus;

namespace OrderTracker.Services.Orders;

public sealed class OrderStreamingService(IOrderStore store, OrderBroadcaster broadcaster)
    : OrderStreaming.OrderStreamingBase
{
    public override async Task WatchOrder(
        WatchOrderRequest request,
        IServerStreamWriter<OrderSnapshot> responseStream,
        ServerCallContext context)
    {
        using var subscription = broadcaster.Subscribe(request.OrderId);

        if (!store.TryGet(request.OrderId, out Order? current) || current is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Order not found."));
        }

        await responseStream.WriteAsync(ToSnapshot(current), context.CancellationToken);
        if (current.Status == DomainStatus.Delivered)
        {
            return;
        }

        await foreach (Order update in subscription.Reader.ReadAllAsync(context.CancellationToken))
        {
            if (update.Version <= current.Version)
            {
                continue;
            }

            await responseStream.WriteAsync(ToSnapshot(update), context.CancellationToken);
            current = update;

            if (current.Status == DomainStatus.Delivered)
            {
                return;
            }
        }
    }

    private static OrderSnapshot ToSnapshot(Order order) => new()
    {
        Id = order.Id,
        Status = order.Status switch
        {
            DomainStatus.Placed => ProtoStatus.Placed,
            DomainStatus.Preparing => ProtoStatus.Preparing,
            DomainStatus.OnTheWay => ProtoStatus.OnTheWay,
            DomainStatus.Delivered => ProtoStatus.Delivered,
            _ => ProtoStatus.Unspecified
        },
        UpdatedAt = Timestamp.FromDateTimeOffset(order.UpdatedAt),
        Version = order.Version
    };
}
