// Run with Node.js 22+ while the backend is running.
const baseUrl = process.env.API_URL ?? 'http://localhost:5067';
const signal = AbortSignal.timeout(45000);

const created = await fetch(`${baseUrl}/orders`, { method: 'POST', signal });
if (!created.ok) throw new Error(`Create failed: ${created.status}`);
const order = await created.json();

// WatchOrderRequest has one short string field (field number 1).
const id = Buffer.from(order.id);
if (id.length >= 128) throw new Error('Unexpected order ID length');
const payload = Buffer.concat([Buffer.from([10, id.length]), id]);
const frame = Buffer.alloc(5 + payload.length);
frame.writeUInt32BE(payload.length, 1);
payload.copy(frame, 5);

const response = await fetch(`${baseUrl}/ordertracker.v1.OrderStreaming/WatchOrder`, {
  method: 'POST',
  headers: {
    'content-type': 'application/grpc-web+proto',
    'x-grpc-web': '1',
  },
  body: frame,
  signal,
});
if (!response.ok || !response.body) throw new Error(`Watch failed: ${response.status}`);

let buffer = Buffer.alloc(0);
let snapshots = 0;
let trailers = '';
for await (const chunk of response.body) {
  buffer = Buffer.concat([buffer, chunk]);
  while (buffer.length >= 5 && buffer.length >= 5 + buffer.readUInt32BE(1)) {
    const length = buffer.readUInt32BE(1);
    const flags = buffer[0];
    const data = buffer.subarray(5, 5 + length);
    buffer = buffer.subarray(5 + length);

    if (flags === 128) {
      trailers = data.toString();
      continue;
    }

    if (flags !== 0) throw new Error(`Unexpected frame flags: ${flags}`);
    console.log(`Received protobuf snapshot ${++snapshots}`);

    // Advance only after receiving a frame to verify incremental streaming.
    if (snapshots < 4) {
      const advanced = await fetch(`${baseUrl}/orders/${order.id}/advance`, { method: 'POST', signal });
      if (!advanced.ok) throw new Error(`Advance failed: ${advanced.status}`);
    }
  }
}

if (snapshots !== 4 || buffer.length || !trailers.includes('grpc-status: 0')) {
  throw new Error('Incomplete gRPC-Web stream');
}
console.log('gRPC-Web stream completed successfully');
