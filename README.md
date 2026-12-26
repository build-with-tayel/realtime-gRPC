# Realtime gRPC Streaming

An educational order tracker demonstrating server-streaming gRPC with ASP.NET Core and Protocol Buffers.

## Backend

Requires .NET SDK 11.0.101 (or a later patch of the same feature band).

```sh
dotnet build apps/backend/OrderTracker.sln
dotnet run --project apps/backend
```

Development listeners:

| Address | Protocol |
| --- | --- |
| `http://localhost:5067` | HTTP/1.1 REST and gRPC-Web |
| `http://localhost:5068` | HTTP/2 native gRPC |

## Try the stream

Create an order:

```sh
curl -X POST http://localhost:5067/orders
```

Watch the returned ID using [grpcurl](https://github.com/fullstorydev/grpcurl):

```sh
grpcurl -plaintext -import-path apps/backend/Protos -proto orders.proto \
  -d '{"orderId":"ORD-0001"}' localhost:5068 ordertracker.v1.OrderStreaming/WatchOrder
```

In another terminal, advance the order three times.

```sh
curl -X POST http://localhost:5067/orders/ORD-0001/advance
```

The stream sends the current snapshot immediately, followed by each newer version. It completes when the order is delivered. Each subscriber has a bounded snapshot queue, and cancellation releases its subscription.

## Expo compatibility spike

Native Node gRPC clients depend on Node HTTP/2 APIs, which are unavailable in Expo Go. The selected bridge is ASP.NET Core gRPC-Web with a streaming Fetch client. This keeps the protobuf contract and server-streaming RPC.

The backend enables gRPC-Web on its HTTP/1.1 development listener. The following reproducible Node.js 22+ spike verifies binary gRPC-Web framing, incremental delivery and successful completion:

```sh
node scripts/grpc-web-smoke.mjs
```

The spike received four protobuf frames and a successful gRPC trailer. Native Expo device compatibility and integration with Expo's streaming Fetch API remain to be validated during mobile implementation.

References:

- [ASP.NET Core gRPC-Web](https://learn.microsoft.com/aspnet/core/grpc/grpcweb)
- [Expo Fetch API](https://docs.expo.dev/versions/latest/sdk/expo/#expofetch-api)
- [gRPC Node implementation](https://github.com/grpc/grpc-node)
