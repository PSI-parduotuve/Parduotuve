#!/usr/bin/env bash
set -euo pipefail

api_url="${API_URL:-http://127.0.0.1:5180}"
log_file="$(mktemp)"
api_pid=""

cleanup() {
  if [[ -n "$api_pid" ]]; then
    kill "$api_pid" 2>/dev/null || true
    wait "$api_pid" 2>/dev/null || true
  fi
  if [[ "${KEEP_MONITORING_STACK:-false}" != "true" ]]; then
    docker compose down
  fi
  rm -f "$log_file"
}
trap cleanup EXIT

docker compose up -d otel-collector prometheus

ASPNETCORE_URLS="$api_url" \
ASPNETCORE_ENVIRONMENT=Development \
OTEL_SERVICE_NAME=eshop-api \
OTEL_EXPORTER_OTLP_METRICS_ENDPOINT=http://localhost:4317 \
OTEL_METRIC_EXPORT_INTERVAL=1000 \
dotnet run --no-build --configuration Release --project EShop.Api/EShop.Api.csproj \
  --no-launch-profile \
  >"$log_file" 2>&1 &
api_pid=$!

for _ in $(seq 1 60); do
  if curl --fail --silent "$api_url/health/live" >/dev/null; then
    break
  fi
  if ! kill -0 "$api_pid" 2>/dev/null; then
    cat "$log_file"
    echo "API exited before becoming healthy" >&2
    exit 1
  fi
  sleep 1
done

if ! curl --fail --silent "$api_url/health/live" >/dev/null; then
  cat "$log_file"
  echo "API did not become healthy within 60 seconds" >&2
  exit 1
fi

query='sum(http_server_request_duration_seconds_count{service_name="eshop-api"})'
for _ in $(seq 1 60); do
  if curl --fail --silent --get \
    --data-urlencode "query=$query" \
    http://localhost:9090/api/v1/query \
    | jq --exit-status '.status == "success" and (.data.result | length > 0)' >/dev/null; then
    echo "Monitoring smoke test passed: API request metrics reached Prometheus"
    exit 0
  fi
  sleep 2
done

cat "$log_file"
echo "API request metrics did not reach Prometheus within 120 seconds" >&2
exit 1
