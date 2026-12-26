using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OrderTracker.Contracts.Grpc;
using OrderTracker.Interfaces.Orders;
using OrderTracker.Services.Orders;

namespace OrderTracker.Api.Tests;

public sealed class OrderStreamingTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OrderStreamingTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AdvancePublishesNewVersionsAndCompletesOnDelivery()
    {
        using var channel = CreateChannel();
        var client = new OrderStreaming.OrderStreamingClient(channel);
        var store = _factory.Services.GetRequiredService<IOrderStore>();
        var broadcaster = _factory.Services.GetRequiredService<OrderBroadcaster>();
        var order = store.Create();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var call = client.WatchOrder(new WatchOrderRequest { OrderId = order.Id }, cancellationToken: timeout.Token);

        Assert.True(await call.ResponseStream.MoveNext(timeout.Token));
        Assert.Equal(OrderStatus.Placed, call.ResponseStream.Current.Status);
        Assert.Equal(0, call.ResponseStream.Current.Version);
        Assert.Equal(1, broadcaster.GetSubscriberCount(order.Id));

        using var http = _factory.CreateClient();
        foreach (var expected in new[] { OrderStatus.Preparing, OrderStatus.OnTheWay, OrderStatus.Delivered })
        {
            using var response = await http.PostAsync($"/orders/{order.Id}/advance", null, timeout.Token);
            response.EnsureSuccessStatusCode();
            Assert.True(await call.ResponseStream.MoveNext(timeout.Token));
            Assert.Equal(expected, call.ResponseStream.Current.Status);
            Assert.Equal((long)expected - 1, call.ResponseStream.Current.Version);
        }

        Assert.False(await call.ResponseStream.MoveNext(timeout.Token));
        Assert.Equal(0, broadcaster.GetSubscriberCount(order.Id));
    }

    [Fact]
    public async Task CancelledStreamReleasesSubscriber()
    {
        using var channel = CreateChannel();
        var client = new OrderStreaming.OrderStreamingClient(channel);
        var store = _factory.Services.GetRequiredService<IOrderStore>();
        var broadcaster = _factory.Services.GetRequiredService<OrderBroadcaster>();
        var order = store.Create();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var call = client.WatchOrder(new WatchOrderRequest { OrderId = order.Id }, cancellationToken: cancellation.Token);

        Assert.True(await call.ResponseStream.MoveNext(cancellation.Token));
        Assert.Equal(1, broadcaster.GetSubscriberCount(order.Id));
        cancellation.Cancel();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (broadcaster.GetSubscriberCount(order.Id) != 0)
        {
            await Task.Delay(10, timeout.Token);
        }

        Assert.Equal(0, broadcaster.GetSubscriberCount(order.Id));
    }

    [Fact]
    public async Task MissingOrderReturnsNotFoundAndReleasesSubscriber()
    {
        using var channel = CreateChannel();
        var client = new OrderStreaming.OrderStreamingClient(channel);
        var broadcaster = _factory.Services.GetRequiredService<OrderBroadcaster>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var call = client.WatchOrder(new WatchOrderRequest { OrderId = "missing" }, cancellationToken: timeout.Token);

        var exception = await Assert.ThrowsAsync<RpcException>(() => call.ResponseStream.MoveNext(timeout.Token));
        Assert.Equal(StatusCode.NotFound, exception.StatusCode);
        Assert.Equal(0, broadcaster.GetSubscriberCount("missing"));
    }

    private GrpcChannel CreateChannel() => GrpcChannel.ForAddress(
        _factory.Server.BaseAddress,
        new GrpcChannelOptions { HttpHandler = _factory.Server.CreateHandler() });
}
