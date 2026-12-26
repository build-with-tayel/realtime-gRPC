using Google.Protobuf.WellKnownTypes;
using OrderTracker.Contracts.Grpc;
using OrderTracker.Models.Orders;
using DomainStatus = OrderTracker.Models.Orders.OrderStatus;
using ProtoStatus = OrderTracker.Contracts.Grpc.OrderStatus;

namespace OrderTracker.Services.Orders;

public static class OrderSnapshotMapper
{
    public static OrderSnapshot ToSnapshot(Order order) => new()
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
