# Realtime gRPC Streaming

An educational order tracker demonstrating server-streaming gRPC with ASP.NET Core and Protocol Buffers.

gRPC is a remote procedure call (RPC) framework that uses HTTP/2 for native transport and Protocol Buffers (Protobuf) by default for service contracts and binary message serialization. It supports unary calls and client, server and bidirectional streaming, enabling strongly typed communication between services and compatible clients.

## Real-time series

Follow the same order-tracking demo across eight techniques.

- [01 · Short polling](https://github.com/build-with-tayel/realtime-short-polling/blob/dev/README.md)
- [02 · Long polling](https://github.com/build-with-tayel/realtime-long-polling/blob/dev/README.md)
- [03 · Server-Sent Events](https://github.com/build-with-tayel/realtime-sse/blob/dev/README.md)
- [04 · WebSockets](https://github.com/build-with-tayel/realtime-websockets/blob/dev/README.md)
- [05 · SignalR](https://github.com/build-with-tayel/realtime-signalr/blob/dev/README.md)
- [06 · Azure Web PubSub](https://github.com/build-with-tayel/realtime-managed-pubsub/blob/dev/README.md)
- **07 · gRPC streaming (current)**
- [08 · WebTransport](https://github.com/build-with-tayel/realtime-web-transport/blob/dev/README.md)

## Architecture

gRPC defines remote procedure calls and their messages in a `.proto` contract. Native gRPC uses HTTP/2 and binary Protocol Buffers. The server can send multiple messages on a single RPC, so the client receives status changes as they occur.

```mermaid
flowchart LR
    Swagger["Swagger / REST"] --> API["ASP.NET Core order API"]
    API --> Store["In-memory order store"]
    Store --> Broadcaster["Per-order broadcaster"]
    Broadcaster --> Stream["WatchOrder RPC"]
    Stream -->|"HTTP/2 + protobuf"| Terminal["grpcurl"]
    Stream -->|"gRPC-Web + protobuf"| Mobile["Expo + Connect-ES"]
```

The order contract lives in [orders.proto](apps/backend/Protos/orders.proto). The generated mobile client consumes the same schema, and the gRPC-Web middleware adapts HTTP/1.1 requests to the same RPC implementation.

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

The demo uses these four states and monotonically increasing versions.

```mermaid
sequenceDiagram
    participant Client as Expo or grpcurl
    participant API as Order API
    participant Store as Order store
    Client->>API: POST /orders
    API->>Store: Create order
    API-->>Client: Placed, v0
    Client->>API: WatchOrder(order_id)
    API-->>Client: Placed, v0
    loop Preparing, OnTheWay, Delivered
        Note over API: Advance via Swagger
        API->>Store: Advance and publish
        API-->>Client: New protobuf snapshot
    end
    API-->>Client: Stream complete
```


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

## Repeatable smoke tests

With the API running, install [grpcurl](https://github.com/fullstorydev/grpcurl) or use the versioned installer:

```sh
bash scripts/install-grpcurl.sh /tmp/realtime-grpcurl
GRPCURL=/tmp/realtime-grpcurl/grpcurl bash scripts/grpc-smoke.sh
node scripts/grpc-web-smoke.mjs
```

The native smoke test creates an order, opens WatchOrder, waits for each snapshot before advancing and asserts exactly four versions followed by successful completion. The gRPC-Web smoke checks incremental binary frame delivery and the final gRPC status trailer.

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

## Trade-offs and comparison

### Pros

| Advantage | What it means |
|---|---|
| High performance and compact payloads | Binary Protobuf encoding can reduce message sizes and serialization overhead compared with JSON or XML. HTTP/2 supports multiplexed RPCs, header compression and connection reuse. Actual performance depends on the payload, implementation and network. |
| First-class streaming | Native gRPC supports unary, server-streaming, client-streaming and bidirectional RPCs. Multiple RPCs can share an HTTP/2 connection, and streaming delivers messages incrementally. |
| Strict contracts and code generation | Shared `.proto` schemas define service methods and typed messages. Generated client and server code supports languages such as C#, Go, Java, Python, C++ and JavaScript, helping catch type mismatches during development. |
| RPC lifecycle and security | gRPC supports configurable deadlines, cancellation, status codes, interceptors and TLS-secured channels. Applications can integrate authentication, tracing and retry policies into the RPC lifecycle. |

See [gRPC core concepts](https://grpc.io/docs/what-is-grpc/core-concepts/), [deadlines](https://grpc.io/docs/guides/deadlines/) and [ASP.NET Core performance guidance](https://learn.microsoft.com/en-us/aspnet/core/grpc/performance).

### Cons

| Disadvantage | What it means |
|---|---|
| Limited native browser support | Browser networking APIs lack the transport controls needed for native gRPC. gRPC-Web middleware or a translating proxy enables unary and server-streaming calls, with client-streaming and bidirectional streaming unavailable through gRPC-Web. |
| Binary payloads and additional tooling | Protobuf messages require schema-aware decoding. Tools such as grpcurl, generated clients or JSON transcoding help inspect and invoke RPCs. Standard curl requests are convenient for the demo's REST and transcoded unary endpoints. |
| Schema management and learning curve | Teams must maintain shared contracts, code generation and backward-compatible schema evolution. Field numbers and types require careful management across independently deployed services. |
| Proxy, load-balancer and caching complexity | Native gRPC requires compatible HTTP/2 infrastructure. Connection-level load balancing can concentrate multiplexed calls on one server, while gRPC-aware proxies or client-side balancing distribute calls across endpoints. Long-lived streams stay on their selected endpoint. Ordinary REST caching patterns do not readily apply. |

See [gRPC-Web in ASP.NET Core](https://learn.microsoft.com/en-us/aspnet/core/grpc/grpcweb), [gRPC versus HTTP APIs](https://learn.microsoft.com/en-us/aspnet/core/grpc/comparison) and [client-side load balancing](https://learn.microsoft.com/en-us/aspnet/core/grpc/loadbalancing).

### RPC streaming modes

| Mode | Client sends | Server returns | Example |
|---|---|---|---|
| Unary | One request | One response | Read an order using `GetOrder`. |
| Server streaming | One request | A stream of responses | Subscribe to order updates using `WatchOrder`. |
| Client streaming | A stream of requests | One response | Upload batches of telemetry and receive a summary. |
| Bidirectional streaming | A stream of requests | An independent stream of responses | Exchange real-time messages between services. |

This demo implements unary and server-streaming RPCs. The Expo client uses gRPC-Web with streaming Fetch, while grpcurl uses native gRPC over HTTP/2.

### Connection and recovery trade-offs

| Technique | Delivery model | Application responsibility |
|---|---|---|
| Short polling | Repeated HTTP requests | Polling interval and version checks |
| Long polling | Held HTTP requests | Timeout, cancellation and renewed requests |
| SSE | One-way HTTP event stream | Event parsing, reconnect and recovery |
| WebSockets | Bidirectional messages | Message protocol, subscriptions and reconnect |
| SignalR | Hub calls and events | Groups, authorization and recovery |
| Azure Web PubSub | Managed broker fan-out | Token negotiation, publishing and recovery |
| gRPC streaming | Typed messages over a streaming RPC | Schema compatibility, subscription lifecycle and stream recovery |

Each order watcher in this demo has a bounded snapshot queue. With 1,000 clients tracking three orders each, there would be about 3,000 active streaming RPCs. Native HTTP/2 can multiplex streams on shared connections, subject to concurrency limits. The physical connection count depends on the transport, client and hosting path.

On reconnect, the client receives the current snapshot and ignores older versions. Cancellation releases the subscription. Multiple backend instances require shared order state and distributed event delivery. Durable replay requires a persistent event log.

### When to use gRPC

- Internal microservice communication across different programming languages.
- Typed service contracts and efficient binary payloads for high-throughput RPC APIs.
- Low-latency streaming pipelines, telemetry ingestion and continuous service-to-service updates.

For simple CRUD or public browser-facing APIs, REST/JSON is often easier to adopt. For one-way browser feeds, [SSE](https://github.com/build-with-tayel/realtime-sse/blob/dev/README.md) provides a simpler streaming model.

See [ADR 001](docs/adr-001-use-grpc-streaming.md).

## CI and deployment

Pull requests targeting dev, staging and prod validate title, description and promotion path. CI runs backend formatting, Release build, xUnit tests, native gRPC and gRPC-Web smoke tests, NuGet audit, mobile lint/typecheck/Expo Doctor, generated protobuf checks, iOS/Android bundles, npm audit and Bicep compilation.

Mobile audit reports moderate advisories and fails on high or critical severity. The deployment entry points are disabled. See [Azure deployment preparation](docs/azure-deployment.md) for OIDC setup, what-if, pricing and the activation process.

## Video recording

Demo sequence: start the backend and mobile app, create an order, open the native stream with grpcurl, advance the order in Swagger and show the mobile progress changing in real time. Finish by showing the delivered state, completed stream and zero subscriber count in the backend log.
