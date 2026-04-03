#!/usr/bin/env bash
# =============================================================================
# smoke-test.sh — Quick validation against a running Docker Compose stack
#
# Usage:
#   ./scripts/smoke-test.sh [BASE_URL]
#   BASE_URL defaults to http://localhost:8080
# =============================================================================
set -euo pipefail

BASE="${1:-http://localhost:8080}"
API_KEY="${GATEWAY_API_KEY:-dev-api-key-change-in-prod}"
PASS=0
FAIL=0

green() { echo -e "\033[0;32m✔ $*\033[0m"; }
red()   { echo -e "\033[0;31m✖ $*\033[0m"; }

check() {
  local label="$1"; shift
  if "$@"; then
    green "$label"
    PASS=$((PASS + 1))
  else
    red "$label"
    FAIL=$((FAIL + 1))
  fi
}

# ---------------------------------------------------------------------------
# 1. GET /health → 200
# ---------------------------------------------------------------------------
check "GET /health returns 200" \
  bash -c "status=\$(curl -s -o /dev/null -w '%{http_code}' $BASE/health); [ \"\$status\" = '200' ]"

# ---------------------------------------------------------------------------
# 2. GET /metrics → 200 with Prometheus content
# ---------------------------------------------------------------------------
check "GET /metrics returns 200 with 'gateway_' metrics" \
  bash -c "curl -sf $BASE/metrics | grep -q 'gateway_'"

# ---------------------------------------------------------------------------
# 3. POST /api/v1/publish without API key → 401
# ---------------------------------------------------------------------------
check "POST /api/v1/publish without key returns 401" \
  bash -c "status=\$(curl -s -o /dev/null -w '%{http_code}' -X POST $BASE/api/v1/publish \
    -H 'Content-Type: application/json' \
    -d '{\"topic\":\"test\",\"eventName\":\"E\",\"data\":{}}'); [ \"\$status\" = '401' ]"

# ---------------------------------------------------------------------------
# 4. POST /api/v1/publish with valid key → 202
# ---------------------------------------------------------------------------
check "POST /api/v1/publish with valid key returns 202" \
  bash -c "status=\$(curl -s -o /dev/null -w '%{http_code}' -X POST $BASE/api/v1/publish \
    -H 'Content-Type: application/json' \
    -H 'X-Api-Key: $API_KEY' \
    -d '{\"topic\":\"smoke\",\"eventName\":\"SmokeTest\",\"data\":{\"ok\":true}}'); [ \"\$status\" = '202' ]"

# ---------------------------------------------------------------------------
# 5. WebSocket upgrade → 101 Switching Protocols
#    (requires curl ≥ 7.86 with --http1.1 -N)
# ---------------------------------------------------------------------------
check "WebSocket upgrade /hubs/gateway → 101" \
  bash -c "status=\$(curl -s -o /dev/null -w '%{http_code}' \
    --http1.1 \
    -H 'Upgrade: websocket' \
    -H 'Connection: Upgrade' \
    -H 'Sec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==' \
    -H 'Sec-WebSocket-Version: 13' \
    $BASE/hubs/gateway); [ \"\$status\" = '101' ]"

# ---------------------------------------------------------------------------
# 6. Latency check: POST publish < 200 ms
# ---------------------------------------------------------------------------
check "POST /api/v1/publish latency < 200 ms" \
  bash -c "ms=\$(curl -s -o /dev/null -w '%{time_total}' -X POST $BASE/api/v1/publish \
    -H 'Content-Type: application/json' \
    -H 'X-Api-Key: $API_KEY' \
    -d '{\"topic\":\"latency\",\"eventName\":\"Latency\",\"data\":{}}' \
    | awk '{printf \"%d\", \$1 * 1000}'); [ \"\$ms\" -lt 200 ]"

# ---------------------------------------------------------------------------
# Result
# ---------------------------------------------------------------------------
echo ""
echo "Smoke test complete: $PASS passed, $FAIL failed"
[ "$FAIL" -eq 0 ]
