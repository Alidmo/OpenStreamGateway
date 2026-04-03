#!/usr/bin/env bash
# =============================================================================
# docker-test.sh — Full Docker Compose integration test
#
# 1. Brings up the stack
# 2. Waits for all services to be healthy
# 3. Runs smoke-test.sh
# 4. Asserts Prometheus scraped gateway metrics
# 5. Tears down the stack
# =============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$(dirname "$SCRIPT_DIR")"

cd "$PROJECT_DIR"

green() { echo -e "\033[0;32m✔ $*\033[0m"; }
red()   { echo -e "\033[0;31m✖ $*\033[0m"; }

cleanup() {
  echo "Tearing down stack..."
  docker compose down --remove-orphans --volumes 2>/dev/null || true
}
trap cleanup EXIT

# ---------------------------------------------------------------------------
# 1. Build + Start
# ---------------------------------------------------------------------------
echo "Building images..."
docker compose build --quiet

echo "Starting stack..."
docker compose up -d

# ---------------------------------------------------------------------------
# 2. Wait for services (max 90 s)
# ---------------------------------------------------------------------------
echo "Waiting for services to be healthy..."
MAX_WAIT=90
ELAPSED=0
until docker compose ps --format json 2>/dev/null | python3 -c "
import sys, json
services = [json.loads(l) for l in sys.stdin if l.strip()]
unhealthy = [s for s in services if s.get('Health','') not in ('healthy','')]
sys.exit(len(unhealthy))
" 2>/dev/null; do
  if [ "$ELAPSED" -ge "$MAX_WAIT" ]; then
    red "Services did not become healthy within ${MAX_WAIT}s"
    docker compose ps
    docker compose logs --tail=50
    exit 1
  fi
  sleep 3
  ELAPSED=$((ELAPSED + 3))
done
green "All services healthy"

# Give Nginx time to register upstream servers
sleep 3

# ---------------------------------------------------------------------------
# 3. Smoke tests
# ---------------------------------------------------------------------------
bash "$SCRIPT_DIR/smoke-test.sh" "http://localhost:8080"

# ---------------------------------------------------------------------------
# 4. Assert Prometheus scraped gateway_ metrics
# ---------------------------------------------------------------------------
echo "Checking Prometheus scraped gateway metrics..."
MAX_WAIT_PROM=30
ELAPSED_PROM=0
until curl -sf "http://localhost:9090/api/v1/query?query=gateway_events_published_total" \
  | python3 -c "import sys,json; d=json.load(sys.stdin); sys.exit(0 if d['status']=='success' else 1)" 2>/dev/null; do
  if [ "$ELAPSED_PROM" -ge "$MAX_WAIT_PROM" ]; then
    red "Prometheus did not scrape gateway metrics within ${MAX_WAIT_PROM}s"
    exit 1
  fi
  sleep 3
  ELAPSED_PROM=$((ELAPSED_PROM + 3))
done
green "Prometheus is scraping gateway metrics"

green "All docker-test checks passed!"
