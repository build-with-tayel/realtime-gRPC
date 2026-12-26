function parseUrl(value: string | undefined, name: string): string {
  if (!value) throw new Error(`${name} is required. Copy .env.example to .env.local.`);
  const url = new URL(value);
  if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password || url.search || url.hash) {
    throw new Error(`${name} must be an HTTP(S) base URL without credentials, a query or a fragment.`);
  }
  return url.toString().replace(/\/+$/, '');
}

const apiBaseUrl = parseUrl(process.env.EXPO_PUBLIC_API_URL, 'EXPO_PUBLIC_API_URL');

export const config = {
  apiBaseUrl,
  grpcWebBaseUrl: parseUrl(process.env.EXPO_PUBLIC_GRPC_WEB_URL ?? apiBaseUrl, 'EXPO_PUBLIC_GRPC_WEB_URL'),
} as const;
