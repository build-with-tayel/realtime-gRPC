#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."

api_url="${API_BASE_URL:-http://localhost:5067}"
grpc_target="${GRPC_TARGET:-localhost:5068}"
grpcurl_bin="${GRPCURL:-grpcurl}"
packages="$(dotnet nuget locals global-packages --list | sed 's/^global-packages: //')"
proto_imports="${packages%/}/microsoft.aspnetcore.grpc.jsontranscoding/11.0.1/content/protos"

stream_output="$(mktemp)"
stream_pid=''
cleanup() {
  if [[ -n "$stream_pid" ]]; then
    kill "$stream_pid" 2>/dev/null || true
    wait "$stream_pid" 2>/dev/null || true
  fi
  rm -f "$stream_output"
}
trap cleanup EXIT

order="$(curl --fail --silent --show-error --max-time 10 -X POST "$api_url/orders")"
order_id="$(jq -er '.id' <<< "$order")"
jq -e '.status == "Placed" and .version == 0' <<< "$order" >/dev/null
request="$(jq -nc --arg id "$order_id" '{orderId: $id}')"

transport_args=(-max-time 45 -emit-defaults)
if [[ "${GRPC_PLAINTEXT:-true}" == true ]]; then
  transport_args+=(-plaintext)
fi

"$grpcurl_bin" "${transport_args[@]}" \
  -import-path apps/backend/Protos -import-path "$proto_imports" -proto orders.proto \
  -d "$request" "$grpc_target" ordertracker.v1.OrderStreaming/WatchOrder >"$stream_output" &
stream_pid=$!

wait_for_snapshot() {
  local status="$1" version="$2"
  for ((attempt=0; attempt<100; attempt++)); do
    if jq -se --arg status "$status" --arg id "$order_id" --arg version "$version" \
      'any(.[]; .status == $status and .id == $id and (.version | tostring) == $version)' \
      "$stream_output" >/dev/null 2>&1; then
      return
    fi
    sleep 0.1
  done
  cat "$stream_output" >&2
  echo "Timed out waiting for $status version $version" >&2
  return 1
}

wait_for_snapshot ORDER_STATUS_PLACED 0
statuses=(Preparing OnTheWay Delivered)
proto_statuses=(ORDER_STATUS_PREPARING ORDER_STATUS_ON_THE_WAY ORDER_STATUS_DELIVERED)
for index in 0 1 2; do
  version=$((index + 1))
  advanced="$(curl --fail --silent --show-error --max-time 10 -X POST "$api_url/orders/$order_id/advance")"
  jq -e --arg status "${statuses[$index]}" --argjson version "$version" \
    '.status == $status and .version == $version' <<< "$advanced" >/dev/null
  wait_for_snapshot "${proto_statuses[$index]}" "$version"
done

wait "$stream_pid"
stream_pid=''
jq -se --arg id "$order_id" '
  length == 4 and all(.[]; .id == $id) and
  map(.status) == ["ORDER_STATUS_PLACED","ORDER_STATUS_PREPARING","ORDER_STATUS_ON_THE_WAY","ORDER_STATUS_DELIVERED"] and
  map(.version | tonumber) == [0,1,2,3]
' "$stream_output" >/dev/null
cat "$stream_output"
echo 'Native gRPC stream completed successfully'
