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
grpcurl -plaintext -import-path apps/backend/Protos \
  -import-path "$HOME/.nuget/packages/microsoft.aspnetcore.grpc.jsontranscoding/11.0.1/content/protos" \
  -proto orders.proto \
  -d '{"orderId":"ORD-0001"}' localhost:5068 ordertracker.v1.OrderStreaming/WatchOrder
```

Open [Swagger UI](http://localhost:5067/swagger/index.html) and execute `POST /orders/{id}/advance` three times with the same ID. Alternatively, run this command three times in another terminal.

```sh
curl -X POST http://localhost:5067/orders/ORD-0001/advance
```

The stream sends the current snapshot immediately, followed by each newer version. It completes when the order is delivered. Each subscriber has a bounded snapshot queue, and cancellation releases its subscription.

## OpenAPI and JSON transcoding

- Swagger UI: `http://localhost:5067/swagger/index.html`
- OpenAPI document: `http://localhost:5067/openapi/v1.json`
- Transcoded unary RPC: `GET /grpc/orders/{order_id}`

The unary `GetOrder` RPC returns the protobuf snapshot as JSON through its annotated HTTP route. Native gRPC and gRPC-Web continue to use protobuf frames for `WatchOrder`. OpenAPI and Swagger UI are available in Development and Staging.

.NET 11 deprecated the experimental gRPC Swagger package. This project uses built-in OpenAPI with Swagger UI and explicitly describes the transcoded route. See the [ASP.NET Core deprecation issue](https://github.com/dotnet/aspnetcore/issues/67134).

## Backend tests

```sh
dotnet test apps/backend/OrderTracker.sln
dotnet format apps/backend/OrderTracker.sln --verify-no-changes
```

Tests cover protobuf status, version and timestamp mapping, streamed updates, successful completion, missing orders and cancellation cleanup.

## Expo compatibility spike

Native Node gRPC clients depend on Node HTTP/2 APIs, which are unavailable in Expo Go. The selected bridge is ASP.NET Core gRPC-Web with a streaming Fetch client. This keeps the protobuf contract and server-streaming RPC.

The backend enables gRPC-Web on its HTTP/1.1 development listener. The following reproducible Node.js 22+ spike verifies binary gRPC-Web framing, incremental delivery and successful completion:

```sh
node scripts/grpc-web-smoke.mjs
```

The spike received four protobuf frames and a successful gRPC trailer. Expo Go on the iPhone 17 Pro simulator also received all four snapshots incrementally using Connect-ES and Expo's streaming Fetch API.

References:

- [ASP.NET Core gRPC-Web](https://learn.microsoft.com/aspnet/core/grpc/grpcweb)
- [Expo Fetch API](https://docs.expo.dev/versions/latest/sdk/expo/#expofetch-api)
- [gRPC Node implementation](https://github.com/grpc/grpc-node)

## Mobile application

With the backend running, start Expo:

```sh
cd apps/mobile
npm ci
cp .env.example .env.local
npm run ios
```

The iOS simulator uses `http://localhost:5067`. For Android, use `http://10.0.2.2:5067` in both environment variables. For a physical device, bind the HTTP listener to a LAN-accessible address (for example `Kestrel__Endpoints__Http__Url=http://0.0.0.0:5067`) and use your computer's LAN address. On Azure, both URLs use the HTTPS App Service endpoint.

Create an order in the app, then advance it in [Swagger UI](http://localhost:5067/swagger/index.html). The progress card displays the current state, snapshot version and connection status. Each order has its own server-streaming subscription. The client reconnects with bounded backoff after a transport failure, ignores older versions, and aborts the subscription when the order is delivered or the component is removed.

The mobile app uses Connect-ES with binary gRPC-Web and `expo/fetch`. The TypeScript client descriptors are generated from the backend contract using Protobuf-ES. After modifying the proto, restore the backend and run `npm run generate:proto` in the mobile app (macOS and Linux).

```sh
npx tsc --noEmit
npm run lint
```

## Azure infrastructure

The subscription-scoped Bicep templates provision separate resource groups for dev, staging and prod, a single-instance Linux App Service Basic plan, and workspace-based Application Insights. The in-memory order store requires one instance for this demo.

Azure App Service terminates TLS at its frontend. The app has an HTTP/1.1 listener on port 8080 for REST and gRPC-Web, and a dedicated HTTP/2 listener on port 8585 for native gRPC. The site enables HTTP/2 and the gRPC-only proxy. The application already implements the gRPC-Web bridge, so it requires no additional Azure proxy resource.

Application Insights is enabled when `APPLICATIONINSIGHTS_CONNECTION_STRING` is configured. Structured stream-open and stream-close logs include the order ID and subscriber count. The App Service health check uses `/health`.

Compile the infrastructure with Bicep CLI:

```sh
bicep build infra/main.bicep --stdout
bicep build-params infra/staging.bicepparam --stdout
```

Cloud deployments are disabled for now. Verify the .NET 11 runtime availability, pricing and Azure what-if output before deployment.

Reference: [Configure gRPC on Azure App Service](https://learn.microsoft.com/azure/app-service/configure-grpc).
