import { Code, ConnectError } from '@connectrpc/connect';
import { useEffect, useState } from 'react';
import { watchOrder } from '../services/orderStream';
import type { Order } from '../types/orders';

type Connection = 'connecting' | 'connected' | 'reconnecting' | 'completed' | 'failed';

export function useOrderStream(orderId: string, delivered: boolean, onOrderUpdated: (order: Order) => void) {
  const [connection, setConnection] = useState<Connection>('connecting');
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (delivered) return;

    const controller = new AbortController();
    let retry: ReturnType<typeof setTimeout> | undefined;
    let failures = 0;

    async function connect() {
      try {
        for await (const snapshot of watchOrder(orderId, controller.signal)) {
          if (controller.signal.aborted) return;
          failures = 0;
          setError(null);
          setConnection(snapshot.status === 'Delivered' ? 'completed' : 'connected');
          onOrderUpdated(snapshot);
          if (snapshot.status === 'Delivered') return;
        }
        throw new Error('Stream closed before delivery.');
      } catch (cause) {
        if (controller.signal.aborted) return;
        if (cause instanceof ConnectError && cause.code === Code.NotFound) {
          setConnection('failed');
          setError('This order no longer exists on the backend. Create a new order.');
          return;
        }
        setConnection('reconnecting');
        setError(cause instanceof Error ? cause.message : 'Order stream disconnected.');
        const delay = Math.min(1000 * 2 ** failures++, 10000);
        retry = setTimeout(() => { void connect(); }, delay);
      }
    }

    void connect();
    return () => {
      controller.abort();
      if (retry) clearTimeout(retry);
    };
  }, [orderId, delivered, onOrderUpdated]);

  return delivered ? { connection: 'completed' as const, error: null } : { connection, error };
}
