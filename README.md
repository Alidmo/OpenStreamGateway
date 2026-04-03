# OpenStreamGateway

A domain-agnostic, business-critical **real-time event orchestrator** — a pluggable "Real-Time Sidecar" for any existing backend.

Any legacy system (PHP monolith, Python microservice, batch job) fires a single `POST /api/v1/publish`. The gateway securely broadcasts that payload via SignalR WebSockets to thousands of connected clients, with horizontal scaling proven by a Redis backplane.

Built as a portfolio piece targeting **Enterprise iGaming** engineering roles (e.g. Nederlandse Loterij), demonstrating mastery of distributed .NET systems, reactive Vue 3 SDK design, and production-grade infrastructure as code.

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────┐
│                        Docker Compose / Azure                    │
│                                                                 │
│  Legacy Backend ──POST /api/v1/publish──► Nginx (port 8080)    │
│                                              │                  │
│                              ┌───────────────┼──────────────┐  │
│                              │               │              │  │
│                           API Replica 1   API Replica 2     │  │
│                           (SignalR Hub)   (SignalR Hub)      │  │
│                              │               │              │  │
│                              └──────Redis 7.4 Backplane──────┘  │
│                                         pub/sub                 │
│                                                                 │
│  Vue 3 Client ──WebSocket──► Nginx ──► API Replica (any)       │
│              ◄─── group event (topic) ──────────────────────── │
└─────────────────────────────────────────────────────────────────┘
```

**Key design decisions:**

| Decision | Rationale |
|---|---|
| Redis backplane (not sticky sessions) | Clients can connect to any replica; no Nginx IP-hash needed |
| `POST /api/v1/publish` accepts arbitrary `data: {}` | Gateway is opaque — works for lottery draws, chat, telemetry equally |
| `X-Api-Key` middleware, not attribute | Centralised enforcement; cannot be accidentally omitted on new endpoints |
| `WebApplicationFactory` × 2 sharing one Testcontainers Redis | Proves backplane cross-process boundary without spinning up real ports |
| Vite proxy → Nginx in dev | Identical request path in dev and production; no CORS workarounds |

---

## Tech Stack

| Layer | Technology |
|---|---|
| **Backend** | C# .NET 9, ASP.NET Core Web API, SignalR (built-in) |
| **Backplane** | Redis 7.4 via `Microsoft.AspNetCore.SignalR.StackExchangeRedis` |
| **Frontend** | Vue 3.5, TypeScript, Vite 8, `@microsoft/signalr` 8.x |
| **State** | Pinia 3.x |
| **BE Testing** | xUnit, NSubstitute, FluentAssertions, Testcontainers.Redis |
| **FE Testing** | Vitest 4, Vue Test Utils 2 |
| **Load Testing** | NBomber 6 |
| **Observability** | prometheus-net 8, Grafana 11 |
| **IaC** | Terraform 1.9+, AzureRM provider ~> 4.0 |
| **DevOps** | Docker Compose (2 API replicas + Redis + Nginx + Prometheus + Grafana + UI) |

> **Note on .NET version:** The project targets `net9.0` (latest stable SDK). Upgrading to .NET 10 when it reaches GA requires changing `<TargetFramework>` and bumping `9.0.x` package versions to `10.0.x`.

---

## Quick Start

### Prerequisites

- [.NET 9 SDK](https://dotnet.microsoft.com/download)
- [Node.js 20+](https://nodejs.org)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### 1. One-time setup

```bash
bash setup.sh
```

### 2. Start the full stack (Docker)

```bash
make run-docker
```

| Service | URL |
|---|---|
| API (via Nginx) | http://localhost:8080 |
| Stream Debugger UI | http://localhost:5173 |
| Prometheus | http://localhost:9090 |
| Grafana | http://localhost:3000 — `admin` / `admin` |

### 3. Try it

Open the **Stream Debugger** at `http://localhost:5173`, enter topic `draws`, click **Connect**, then publish:

```bash
curl -X POST http://localhost:8080/api/v1/publish \
  -H "Content-Type: application/json" \
  -H "X-Api-Key: dev-api-key-change-in-prod" \
  -d '{"topic":"draws","eventName":"DrawResult","data":{"number":42}}'
```

The event appears in the browser log in real time.

---

## Running Tests

### Backend unit tests (no Docker required)

```bash
make test-unit
# 12 tests — GatewayHub subscribe/unsubscribe/metrics + PublishController auth/routing
```

### Frontend unit tests (no Docker required)

```bash
make test-fe
# 18 tests — composable lifecycle, reconnection backoff, UI state transitions
```

### Cross-instance Redis integration test (Docker required)

```bash
make test-integration
```

This is the critical architectural proof. It:

1. Pulls `redis:7.4-alpine` via Testcontainers
2. Creates two `WebApplicationFactory<Program>` instances sharing that Redis container
3. Connects a SignalR test client to **Instance A**
4. Sends `POST /api/v1/publish` to **Instance B**
5. Asserts the client on Instance A receives the event within 5 seconds
6. Also asserts a client subscribed to a *different* topic receives **no** event

### Full Docker integration smoke test

```bash
make docker-test
# Builds images → starts stack → runs smoke-test.sh → asserts Prometheus metrics → tears down
```

---

## Project Structure

```
OpenStreamGateway/
├── src/OpenStream.Api/             # ASP.NET Core Web API
│   ├── Controllers/
│   │   └── PublishController.cs   # POST /api/v1/publish
│   ├── Hubs/
│   │   └── GatewayHub.cs          # SignalR hub (Subscribe/Unsubscribe)
│   ├── Metrics/
│   │   └── GatewayMetrics.cs      # Prometheus counters, histogram, gauge
│   ├── Middleware/
│   │   ├── ApiKeyMiddleware.cs     # X-Api-Key enforcement
│   │   └── TraceIdMiddleware.cs    # X-Trace-Id response header
│   ├── Options/
│   │   └── GatewayOptions.cs      # Strongly-typed config
│   └── Program.cs                 # DI wiring, SignalR + Redis, CORS, metrics
│
├── tests/OpenStream.Tests/
│   ├── Unit/
│   │   ├── GatewayHubTests.cs      # Hub group membership + gauge via NSubstitute
│   │   └── PublishEndpointTests.cs # HTTP auth, routing, 202/401/400
│   └── Integration/
│       └── CrossInstanceDeliveryTests.cs  # The backplane proof
│
├── loadtests/OpenStream.LoadTests/
│   └── GatewaySimulation.cs       # 100 RPS sustained + 500 RPS spike (NBomber 6)
│
├── openstream-ui/                  # Vue 3 TypeScript frontend
│   └── src/
│       ├── composables/
│       │   └── useRealtimeStream.ts  # Generic reusable SDK composable
│       └── views/
│           └── DebuggerView.vue      # Stream debugger dashboard
│
├── docker/
│   ├── nginx/nginx.conf            # WebSocket-aware load balancer config
│   ├── prometheus/prometheus.yml   # Scrape config for api1 + api2
│   └── grafana/provisioning/       # Auto-provisioned Prometheus datasource
│
├── terraform/                      # Azure IaC (AzureRM ~> 4.0)
│   ├── main.tf                     # ACR, Redis Premium, Container Apps, Static Web App
│   ├── variables.tf
│   ├── outputs.tf
│   └── README.md                   # Why Premium Redis is required
│
├── scripts/
│   ├── smoke-test.sh               # 6 endpoint checks + latency assertion
│   └── docker-test.sh              # Full compose up → test → down
│
├── Dockerfile                      # Multi-stage: sdk:9.0 → aspnet:9.0-alpine, non-root
├── docker-compose.yml              # Full local stack
├── Makefile                        # All commands wrapped
└── setup.sh                        # One-time developer bootstrap
```

---

## API Reference

### `POST /api/v1/publish`

Ingests an event and broadcasts it to all SignalR clients subscribed to `topic`.

**Headers**

| Header | Required | Description |
|---|---|---|
| `X-Api-Key` | Yes | Static API key (configured via `Gateway:ApiKey`) |
| `Content-Type` | Yes | `application/json` |

**Request body**

```json
{
  "topic":     "draws",
  "eventName": "DrawResult",
  "data":      { "number": 42, "drawDate": "2026-04-03" }
}
```

`data` is an arbitrary JSON object. The gateway is intentionally opaque to its contents.

**Responses**

| Status | Meaning |
|---|---|
| `202 Accepted` | Event broadcast to group. Body: `{ "traceId": "..." }` |
| `400 Bad Request` | `topic` or `eventName` missing |
| `401 Unauthorized` | `X-Api-Key` absent or incorrect |

**Response headers**

| Header | Description |
|---|---|
| `X-Trace-Id` | Correlation ID (Activity trace ID or random GUID) |

---

### SignalR Hub — `/hubs/gateway`

Connect with `@microsoft/signalr` `HubConnectionBuilder().withUrl('/hubs/gateway')`.

| Client → Server | Signature | Description |
|---|---|---|
| `Subscribe` | `(topic: string)` | Join a SignalR group; starts receiving events for that topic |
| `Unsubscribe` | `(topic: string)` | Leave the group |

Events are received as named messages matching the `eventName` field from the publish payload.

---

## Observability

### Custom Prometheus metrics

| Metric | Type | Labels | Description |
|---|---|---|---|
| `gateway_events_published_total` | Counter | `topic`, `event_name` | Total events published |
| `gateway_publish_duration_ms` | Histogram | — | End-to-end publish latency |
| `gateway_hub_connections_active` | Gauge | — | Current active WebSocket connections |

Scrape endpoint: `GET /metrics`

---

## Nginx WebSocket Configuration

The critical section in `docker/nginx/nginx.conf`:

```nginx
location /hubs/ {
    proxy_pass         http://api_backend;
    proxy_http_version 1.1;          # Required — HTTP/1.1 supports Upgrade
    proxy_set_header   Upgrade    $http_upgrade;   # Required for WS handshake
    proxy_set_header   Connection "upgrade";        # Required for WS handshake
    proxy_read_timeout  3600s;       # Prevent idle WebSocket timeout
}
```

Without `proxy_http_version 1.1` and the two `Upgrade`/`Connection` headers, Nginx does not forward the WebSocket upgrade and SignalR falls back to Server-Sent Events or long-polling, breaking transparent cross-replica delivery.

---

## Terraform / Azure Deployment

See [`terraform/README.md`](terraform/README.md) for full instructions.

**Resources provisioned:**

- Resource Group
- Azure Container Registry (Basic)
- **Azure Cache for Redis — Premium P1** (Standard C1+ minimum; Basic does not support Redis pub/sub)
- Log Analytics Workspace
- Container App Environment + App (min 2 replicas)
- Static Web App (Vue 3 frontend)

```bash
make tf-plan   # preview changes
make tf-apply  # apply (requires Azure credentials)
```

---

## Makefile Commands

```
make setup           Install all dependencies
make build           Build the full solution (Release)
make test            Run all backend tests
make test-unit       Backend unit tests only (no Docker)
make test-integration  Cross-instance Redis integration tests (Docker)
make test-fe         Frontend Vitest tests
make run             Start API in dev mode (requires local Redis)
make run-docker      Start full Docker Compose stack
make docker-test     Build → start → smoke test → tear down
make load-test       NBomber 100/500 RPS load test
make tf-plan         Terraform plan
make tf-apply        Terraform apply
make clean           Remove build artefacts
```

---

## Load Testing

NBomber 6 scenarios in `loadtests/OpenStream.LoadTests/GatewaySimulation.cs`:

| Scenario | Target RPS | Duration | Pass criteria |
|---|---|---|---|
| `sustained_100rps` | 100 | 60 s | Mean latency < 50 ms |
| `spike_500rps` | 500 | 10 s | P95 latency < 200 ms |

HTML + CSV reports written to `loadtests/OpenStream.LoadTests/loadtest-results/`.

---

## Vue 3 SDK — `useRealtimeStream<T>`

Drop-in composable for any Vue 3 project:

```typescript
import { useRealtimeStream } from '@/composables/useRealtimeStream'

const { status, events, error, start, stop } = useRealtimeStream<DrawResult>('draws')

onMounted(() => start())
// status: 'disconnected' | 'connecting' | 'connected' | 'reconnecting' | 'error'
// events: readonly ref of last 200 events, newest first
```

Features:
- Full connection lifecycle management
- Exponential backoff reconnection: 1 s → 2 s → 4 s → 8 s → 16 s (cap)
- Automatic `Unsubscribe` + `stop()` on component unmount
- Generic typed event payload
- 100% unit-tested without a live server (`vi.mock('@microsoft/signalr')`)
