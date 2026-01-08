## Activity Logging & Tracing Framework (C#/.NET)
This repo is a **reference implementation** of an activity logging + distributed tracing framework for an AI **Agent/Copilot** system using **OpenTelemetry + Serilog**, designed to wrap existing services via **decorators** with minimal refactoring.

- **Docs**: see `docs/OBSERVABILITY.md`
- **Sample API**: `src/Agent.SampleApi`
- **Reusable library**: `src/Agent.Observability`

### Quickstart (local trace visualization)
Bring up Grafana + Tempo + OTel Collector:

```bash
cd /workspace/observability
docker compose up -d
```

Run the sample API:

```bash
dotnet run --project /workspace/src/Agent.SampleApi
```

Send a request:

```bash
curl -sS -X POST http://localhost:5000/agent/run \
  -H 'content-type: application/json' \
  -H 'x-session-id: s-123' \
  -H 'x-user-id: u-42' \
  -H 'x-feature: agent' \
  -d '{"message":"What is OpenTelemetry?", "useTool": true}'
```