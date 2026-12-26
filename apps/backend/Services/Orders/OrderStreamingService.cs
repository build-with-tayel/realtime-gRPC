using Grpc.Core;
using OrderTracker.Contracts.Grpc;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Models.Orders;
using DomainStatus = OrderTracker.Models.Orders.OrderStatus;

namespace OrderTracker.Services.Orders;

public sealed class OrderStreamingService(IOrderStore store, OrderBroadcaster broadcaster)
    : OrderStreaming.OrderStreamingBase
{
    public override Task<OrderSnapshot> GetOrder(GetOrderRequest request, ServerCallContext context)
    {
        if (!store.TryGet(request.OrderId, out Order? order) || order is null)
        {
            throw new RpcException(new Status(StatusCode.NotFound, "Order not found."));
        }

        return Task.FromResult(OrderSnapshotMapper.ToSnapshot(order));
    }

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

        await responseStream.WriteAsync(OrderSnapshotMapper.ToSnapshot(current), context.CancellationToken);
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

            await responseStream.WriteAsync(OrderSnapshotMapper.ToSnapshot(update), context.CancellationToken);
            current = update;

            if (current.Status == DomainStatus.Delivered)
            {
                return;
            }
        }
    }

}
