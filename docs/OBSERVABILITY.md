## Goal
Provide **end-to-end activity logging + distributed tracing** for an AI Copilot/Agent workflow (memory → query → embeddings → retrieval → tool calls → LLM), with **correlation by SessionId + TraceId + SpanId**, minimal refactoring via **middleware + DI decorators**, and compatibility with both cloud and on‑prem backends.

This repo includes:
- `src/Agent.Observability/`: reusable instrumentation primitives
- `src/Agent.SampleApi/`: runnable minimal API showing the full activity flow
- `observability/`: local Grafana+Tempo+OTel Collector stack for trace visualization

## Architecture (what to implement in your real app)
- **Distributed tracing (hierarchical spans)**: OpenTelemetry Tracing + `ActivitySource`
  - Each request has a root server span (ASP.NET Core instrumentation)
  - Each agent operation is a child span (memory, embeddings, retrieval, tools, LLM)
  - Add agent-specific tags/events (session, feature, tokens, retrieved_count, scores, etc.)
- **Activity logs (high-volume structured events)**: Serilog JSON logs
  - Every operation emits a normalized `AgentLogEvent` with session/trace/span IDs
  - Send logs to a log analytics store (ClickHouse/Elastic/ADX/Loki)
- **Correlation**:
  - Session correlation via middleware headers/HttpContext items
  - Distributed trace correlation via W3C `traceparent` propagation (automatic with OTel + HttpClient instrumentation)

## Key metadata (fields)
These are implemented as span tags and/or structured log fields:
- **SessionId**: `agent.session.id`
- **TraceId / SpanId**: from `Activity.Current`
- **Feature**: `agent.feature` (agent/copilot)
- **EventType / Status / Duration**: `agent.event.type`, `agent.status`, `duration_ms`
- **User/Tenant**: `enduser.id`, `tenant.id`
- **Embeddings**: `agent.embedding.model`, `agent.embedding.dimensions`
- **Retrieval**: `agent.retrieval.top_k`, `agent.retrieval.retrieved_count`, `agent.retrieval.scores`
- **LLM**: `agent.llm.model`, `agent.llm.tokens.*`
- **Tools**: `agent.tool.*` including iteration count

## Where to look in the code
- **ActivitySource + tags/events**: `src/Agent.Observability/AgentTelemetry.cs`, `src/Agent.Observability/AgentTags.cs`
- **Normalized structured log shape**: `src/Agent.Observability/AgentLogEvent.cs`
- **Request/session correlation middleware**: `src/Agent.Observability/CorrelationMiddleware.cs`
- **OpenTelemetry + Serilog configuration**: `src/Agent.Observability/AgentObservabilityExtensions.cs`
- **Decorator helper**: `src/Agent.Observability/ServiceCollectionDecorateExtensions.cs`
- **Batch operation helper**: `src/Agent.Observability/AgentOperation.cs` (`TraceBatchAsync`)
- **End-to-end agent run**: `src/Agent.SampleApi/Agent/AgentRunner.cs`
- **Per-service wrappers (memory/embeddings/retrieval/LLM/tools)**: `src/Agent.SampleApi/Telemetry/*Decorator.cs`

## Running the sample locally
### 1) Start tracing backend (Grafana + Tempo + OTel Collector)

```bash
cd /workspace/observability
docker compose up -d
```

Grafana: `http://localhost:3000` (anonymous admin enabled).

### 2) Run the sample API

```bash
dotnet run --project /workspace/src/Agent.SampleApi
```

### 3) Call the agent endpoint
Session/user/feature can be passed via headers or body.

```bash
curl -sS -X POST http://localhost:5000/agent/run \
  -H 'content-type: application/json' \
  -H 'x-session-id: s-123' \
  -H 'x-user-id: u-42' \
  -H 'x-feature: agent' \
  -d '{"message":"What is OpenTelemetry?", "useTool": true}'
```

You should see:
- Console logs containing `trace_id`, `span_id`, `agent.session.id`, `agent.event.type`, etc.
- Traces in Grafana Tempo showing `agent.run` with child spans (memory, embeddings, retrieval, tool, llm)

## How to integrate into your existing Copilot/Agent app
### 1) Add packages (minimum)
- OpenTelemetry: `OpenTelemetry`, `OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Instrumentation.AspNetCore`, `OpenTelemetry.Instrumentation.Http`
- Logging: `Serilog.AspNetCore`, `Serilog.Sinks.Console`, `Serilog.Enrichers.Span`

### 2) Add middleware + configuration
In `Program.cs`:
- `builder.AddAgentObservability();`
- `app.UseAgentObservability();` (early in pipeline)

### 3) Wrap existing services using decorators (no refactor)
Register real services as usual, then decorate:
- Memory store interface
- Embedding generator
- Knowledge base retriever
- LLM client
- Tool runner

Each decorator should:
- Start a span (`AgentTelemetry.StartSpan(...)`)
- Set standard tags (`AgentTags.*`)
- Emit an `AgentLogEvent` with arguments/response (redact PII)
- On error: set status + `AddException(ex)`

## Storage recommendations (logs vs traces)
### Trace data (spans)
**Do not store traces in your primary DB**. Use a dedicated tracing backend:
- **On‑prem**: Grafana Tempo, Jaeger, Zipkin
- **Cloud**:
  - Azure Monitor / Application Insights (OTLP supported)
  - Datadog / New Relic / Honeycomb (OTLP)

### Activity logs (high volume, searchable)
Good options (cost-effective at scale):
- **ClickHouse** (fast + cheap for time-series/analytics)
- **Azure Data Explorer (Kusto)** (excellent querying, retention policies)
- **Elasticsearch/OpenSearch** (full-text + flexible, higher cost)
- **Grafana Loki** (log stream focus, cheap-ish, but less “SQL analytics”)

## Suggested schema (ClickHouse) for activity logs
Use a single wide table with a few materialized fields for fast filtering.

```sql
CREATE TABLE agent_activity_logs
(
  ts DateTime64(3) CODEC(DoubleDelta, LZ4),
  session_id String,
  trace_id String,
  span_id String,
  feature LowCardinality(String),
  event_type LowCardinality(String),
  status LowCardinality(String),
  level LowCardinality(String),
  user_id String,
  tenant_id String,
  duration_ms Float64,
  args_json String,
  response_json String,
  message String,
  error_type String,
  error_message String
)
ENGINE = MergeTree
PARTITION BY toYYYYMM(ts)
ORDER BY (ts, session_id, trace_id, span_id, event_type)
TTL ts + INTERVAL 90 DAY DELETE;
```

### Indexing strategy
- Order by `(ts, session_id, trace_id, span_id, event_type)` for:
  - time range scans
  - session drill-down
  - trace drill-down
- Use LowCardinality for common dimensions (feature/event_type/status/level).
- Keep `args_json/response_json` as JSON strings; parse on-demand with JSON functions (or store extracted hot fields separately).

### Example queries
- **All events for a session**:

```sql
SELECT ts, event_type, status, duration_ms, trace_id, span_id
FROM agent_activity_logs
WHERE session_id = 's-123'
ORDER BY ts;
```

- **Top bottlenecks** (p95 by operation):

```sql
SELECT event_type, quantile(0.95)(duration_ms) AS p95_ms, count() AS n
FROM agent_activity_logs
WHERE ts >= now() - INTERVAL 1 DAY AND status = 'success'
GROUP BY event_type
ORDER BY p95_ms DESC;
```

## Retention & sampling (keeping overhead <5%)
- **Trace sampling**:
  - Use `ParentBased(TraceIdRatioBasedSampler)` (already configured)
  - Typical production ratios: 0.01–0.10
  - Always sample on errors (optional: add tail sampling in OTel Collector)
- **Log volume control**:
  - Prefer 1–N logs per request (start/end + major stages)
  - Put detailed intermediate steps into spans/events (sampled) rather than logs (always-on)
- **Batch exporters**: keep OTLP exporter batching enabled (default) to reduce latency.

## Security / compliance (PII)
- Treat `AgentTags.Input`, tool arguments, tool outputs, and LLM outputs as **PII/secrets** by default.
- Recommended approach:
  - Store only **hashes/lengths** and safe metadata in tags
  - Store full text only in a separate system with strict access controls, or not at all
  - Implement redaction for keys like `password`, `token`, `api_key`, `authorization`

## Testing approach
- Unit test decorators:
  - Verify they start spans and set tags
  - Verify they log `AgentLogEvent` and include trace/span IDs
- Integration test:
  - Call API endpoint and assert a trace is exported (use OTel in-memory exporter in tests)

