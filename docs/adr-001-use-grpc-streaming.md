# ADR 001 – Use gRPC server streaming

**Status:** Accepted

## Context

Order tracking requires immediate, typed status updates over a long-lived connection.

## Decision

Define the order snapshot and server-streaming WatchOrder RPC in Protocol Buffers. Serve native clients over HTTP/2 and use ASP.NET Core gRPC-Web with Expo's streaming Fetch API on mobile.

## Consequences

Clients receive compact, versioned snapshots from one typed contract. Generated clients and HTTP/2 hosting add tooling requirements. gRPC-Web supports server streaming in Expo, and the in-memory demo requires a shared store and distributed fan-out to scale across instances.
