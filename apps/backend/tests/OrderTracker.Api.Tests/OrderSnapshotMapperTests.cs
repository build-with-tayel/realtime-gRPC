using OrderTracker.Models.Orders;
using OrderTracker.Services.Orders;
using ProtoStatus = OrderTracker.Contracts.Grpc.OrderStatus;

namespace OrderTracker.Api.Tests;

public sealed class OrderSnapshotMapperTests
{
    [Theory]
    [InlineData(OrderStatus.Placed, ProtoStatus.Placed)]
    [InlineData(OrderStatus.Preparing, ProtoStatus.Preparing)]
    [InlineData(OrderStatus.OnTheWay, ProtoStatus.OnTheWay)]
    [InlineData(OrderStatus.Delivered, ProtoStatus.Delivered)]
    public void MapsSnapshot(OrderStatus status, ProtoStatus expected)
    {
        var time = new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.FromHours(2));
        var order = new Order("ORD-0001", status, time, 17);

        var snapshot = OrderSnapshotMapper.ToSnapshot(order);

        Assert.Equal(order.Id, snapshot.Id);
        Assert.Equal(expected, snapshot.Status);
        Assert.Equal(time.UtcDateTime, snapshot.UpdatedAt.ToDateTime());
        Assert.Equal(order.Version, snapshot.Version);
    }
}
