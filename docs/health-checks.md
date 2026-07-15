# Health Checks

This document describes the health check endpoints exposed by the Inventory Management API, explains the difference between liveness and readiness probes, and shows how Kubernetes and load balancers use them.

---

## Endpoints

| Endpoint | Purpose | Checks included |
|---|---|---|
| `GET /health` | Overall health — monitoring dashboards | All registered checks |
| `GET /health/live` | Liveness — is the process running? | `self` only (no I/O) |
| `GET /health/ready` | Readiness — can the service handle traffic? | `postgresql`, `redis` |

### Response format

All three endpoints return `application/json`. Example:

```json
{
  "status": "Healthy",
  "totalDuration": "00:00:00.0234567",
  "checks": [
    {
      "name": "self",
      "status": "Healthy",
      "duration": "00:00:00.0001",
      "description": "Application process is running."
    },
    {
      "name": "postgresql",
      "status": "Healthy",
      "duration": "00:00:00.0210"
    },
    {
      "name": "redis",
      "status": "Healthy",
      "duration": "00:00:00.0012"
    }
  ]
}
```

`description` is omitted when the check provides none.  
Exception messages are never included to prevent leaking connection strings or internal hostnames.

### HTTP status codes

| Health status | HTTP code |
|---|---|
| `Healthy` | `200 OK` |
| `Degraded` | `200 OK` (service is operational but slower than expected) |
| `Unhealthy` | `503 Service Unavailable` |

---

## Registered checks

| Name | Tag | What it verifies |
|---|---|---|
| `self` | `live` | Opens no connections. Confirms the process is responding to HTTP. |
| `postgresql` | `ready` | Opens a Npgsql connection and executes a lightweight query. |
| `redis` | `ready` | Sends a `PING` command to the Redis server. |

Connection strings are read from `appsettings.json` — nothing is hardcoded.

---

## Liveness vs Readiness

### Liveness

A **liveness** probe answers: *is the application process alive?*

- It performs **no I/O**. It only checks that the process can respond to HTTP requests.
- If a liveness probe fails, the process is presumed deadlocked or crashed and should be **restarted**.
- Checking databases or caches in a liveness probe is a mistake: a temporary Redis outage would cause every pod to restart repeatedly, turning a minor cache failure into a full service outage.

`GET /health/live` → only the `self` check → always `200 OK` unless the process itself cannot respond.

### Readiness

A **readiness** probe answers: *is the application ready to receive traffic?*

- It checks **external dependencies** (database, cache) to confirm the application can actually fulfil requests.
- If a readiness probe fails, the instance is **removed from the load-balancer pool** but is NOT restarted. When the dependency recovers, the probe passes again and the instance rejoins the pool automatically.
- Separating readiness from liveness prevents healthy processes from being killed during transient dependency failures.

`GET /health/ready` → `postgresql` + `redis` → `503` if either is unavailable.

---

## How Kubernetes uses these probes

```yaml
# deployment.yaml (excerpt)
livenessProbe:
  httpGet:
    path: /health/live
    port: 8080
  initialDelaySeconds: 10   # wait for startup
  periodSeconds: 15
  failureThreshold: 3        # restart after 3 consecutive failures

readinessProbe:
  httpGet:
    path: /health/ready
    port: 8080
  initialDelaySeconds: 5
  periodSeconds: 10
  failureThreshold: 2        # remove from Service after 2 consecutive failures
```

**Startup sequence:**

1. Container starts.
2. After `initialDelaySeconds`, Kubernetes begins polling.
3. While `/health/ready` fails (e.g. database migration still running), the pod receives **no traffic** from the Service.
4. Once `/health/ready` returns `200`, the pod is added to the Service endpoint list.
5. If `/health/live` subsequently fails N consecutive times, Kubernetes **kills and restarts** the pod.

**Why this matters:**

- Rolling deployments are safe: new pods only receive traffic after they pass readiness.
- Deadlocked pods are automatically recycled by liveness.
- Transient dependency failures do not cause unnecessary restarts.

---

## How load balancers use these probes

Classic load balancers (AWS ALB, GCP Load Balancer, nginx upstream, HAProxy) periodically poll a health endpoint. When the endpoint returns a non-2xx response, the backend is marked as down and removed from rotation.

Recommended configuration for load balancers:

- **Target**: `GET /health/ready`
- **Healthy threshold**: 2 consecutive `200` responses
- **Unhealthy threshold**: 2 consecutive `503` responses
- **Interval**: 10–30 seconds

Using `/health/ready` (not `/health/live`) ensures the load balancer only sends traffic to instances that can reach their dependencies.

---

## Configuration

Health checks read connection strings from `appsettings.json`:

```json
"ConnectionStrings": {
  "DefaultConnection": "Host=...;Database=...;Username=...;Password=..."
},
"Redis": {
  "ConnectionString": "redis-host:6379"
}
```

Override per environment via `appsettings.{Environment}.json` or environment variables:

```
ConnectionStrings__DefaultConnection=Host=prod-db:5432;...
Redis__ConnectionString=redis-prod:6379
```

---

## Future health checks

| Check | Package | When to add |
|---|---|---|
| **Disk space** | `AspNetCore.HealthChecks.System` | When the service writes files (logs, exports, uploads) |
| **External HTTP API** | `AspNetCore.HealthChecks.Uris` | When a third-party REST dependency is critical for core operations |
| **Message broker (RabbitMQ / Azure Service Bus)** | `AspNetCore.HealthChecks.RabbitMQ` / `AspNetCore.HealthChecks.AzureServiceBus` | When async messaging is introduced |
| **Blob / object storage (Azure Blob, S3)** | `AspNetCore.HealthChecks.Azure.Storage.Blobs` / `AspNetCore.HealthChecks.Aws.S3` | When the service reads or writes to object storage |
| **EF Core migration** | `Microsoft.Extensions.Diagnostics.HealthChecks` (built-in) | To confirm all migrations are applied before taking traffic |
| **Memory pressure** | `AspNetCore.HealthChecks.System` | To detect memory leaks before they cause crashes; report as Degraded, not Unhealthy |

Each future check should be tagged `ready` to appear in the readiness probe and should return `Degraded` (not `Unhealthy`) for non-critical concerns so the load balancer is not flooded with false positives.
