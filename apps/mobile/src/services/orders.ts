import { config } from '../config';
import { orderStatuses, type Order } from '../types/orders';

export class OrderApiError extends Error {}

const requestTimeoutMs = 10000;

async function request(path: string, method: 'GET' | 'POST', signal?: AbortSignal): Promise<unknown> {
  const controller = new AbortController();
  const cancel = () => controller.abort();
  const timer = setTimeout(cancel, requestTimeoutMs);
  signal?.addEventListener('abort', cancel, { once: true });
  if (signal?.aborted) cancel();

  try {
    const response = await fetch(`${config.apiBaseUrl}${path}`, {
      method,
      signal: controller.signal,
    });

    if (!response.ok) {
      throw new OrderApiError(`Order API request failed (${response.status}).`);
    }

    return await response.json();
  } catch (error) {
    if (error instanceof OrderApiError) throw error;
    if (controller.signal.aborted) throw new OrderApiError('Order API request cancelled or timed out.');
    throw new OrderApiError('Could not reach the order API.');
  } finally {
    clearTimeout(timer);
    signal?.removeEventListener('abort', cancel);
  }
}

export function isOrder(value: unknown): value is Order {
  if (!value || typeof value !== 'object') return false;
  const order = value as Partial<Order>;
  return typeof order.id === 'string' &&
    typeof order.status === 'string' && orderStatuses.includes(order.status) &&
    typeof order.version === 'number' && Number.isSafeInteger(order.version) && order.version >= 0 &&
    typeof order.updatedAt === 'string';
}

export async function createOrder(): Promise<Order> {
  const order = await request('/orders', 'POST');
  if (!isOrder(order)) throw new OrderApiError('The API returned an invalid order.');
  return order;
}
