import { createClient } from '@connectrpc/connect';
import { createGrpcWebTransport } from '@connectrpc/connect-web';
import { timestampDate } from '@bufbuild/protobuf/wkt';
import { fetch } from 'expo/fetch';
import { config } from '../config';
import { OrderStreaming, OrderStatus, type OrderSnapshot } from '../generated/orders_pb';
import type { Order } from '../types/orders';

const client = createClient(OrderStreaming, createGrpcWebTransport({
  baseUrl: config.grpcWebBaseUrl,
  fetch,
  useBinaryFormat: true,
}));

function mapSnapshot(snapshot: OrderSnapshot, orderId: string): Order {
  const statuses = {
    [OrderStatus.PLACED]: 'Placed',
    [OrderStatus.PREPARING]: 'Preparing',
    [OrderStatus.ON_THE_WAY]: 'OnTheWay',
    [OrderStatus.DELIVERED]: 'Delivered',
  } as const;
  const status = statuses[snapshot.status as keyof typeof statuses];
  const version = Number(snapshot.version);

  if (snapshot.id !== orderId || !status || !snapshot.updatedAt ||
      !Number.isSafeInteger(version) || version < 0) {
    throw new Error('The stream returned an invalid order snapshot.');
  }

  return { id: snapshot.id, status, version, updatedAt: timestampDate(snapshot.updatedAt).toISOString() };
}

export async function* watchOrder(orderId: string, signal: AbortSignal): AsyncGenerator<Order> {
  for await (const snapshot of client.watchOrder({ orderId }, { signal })) {
    yield mapSnapshot(snapshot, orderId);
  }
}
