# Database Schema Documentation

## Overview

The Agent Tracing framework uses a relational database schema optimized for:
- High-volume write operations
- Efficient time-range queries
- User/tenant filtering
- Full-text search capabilities
- Long-term retention with automatic cleanup

## Primary Database: PostgreSQL

PostgreSQL is recommended for production deployments due to:
- Native JSONB support for flexible metadata
- Advanced indexing capabilities
- Time-series optimizations
- Partitioning support for high-volume scenarios

## Schema Diagram

```
┌─────────────────────┐       ┌─────────────────────┐
│      traces         │       │     activities      │
├─────────────────────┤       ├─────────────────────┤
│ trace_id (PK)       │───┐   │ id (PK)             │
│ session_id          │   │   │ trace_id (FK)       │◀──┐
│ root_span_id        │   │   │ span_id             │   │
│ feature             │   │   │ parent_span_id      │───┘
│ status              │   │   │ session_id          │
│ start_time          │   │   │ name                │
│ end_time            │   │   │ feature             │
│ total_duration_ms   │   │   │ event_type          │
│ user_id             │   │   │ status              │
│ tenant_id           │   │   │ level               │
│ user_input          │   │   │ start_time          │
│ final_response      │   │   │ end_time            │
│ summary_json        │   │   │ duration_ms         │
│ error_json          │   │   │ arguments_json      │
│ metadata_json       │   │   │ response_json       │
│ created_at          │   │   │ metadata_json       │
└─────────────────────┘   │   │ error_json          │
         │                │   │ created_at          │
         │                │   └─────────────────────┘
         ▼                │            │
┌─────────────────────┐   │            ▼
│    trace_tags       │   │   ┌─────────────────────┐
├─────────────────────┤   │   │   activity_tags     │
│ trace_id (PK, FK)   │◀──┘   ├─────────────────────┤
│ key (PK)            │       │ activity_id (PK,FK) │
│ value               │       │ key (PK)            │
└─────────────────────┘       │ value               │
                              └─────────────────────┘
                                       │
                                       │
                              ┌─────────────────────┐
                              │  activity_metrics   │
                              ├─────────────────────┤
                              │ activity_id (PK,FK) │
                              │ key (PK)            │
                              │ value               │
                              └─────────────────────┘
```

## Table Definitions

### traces

Main table for storing complete trace records.

| Column | Type | Description |
|--------|------|-------------|
| trace_id | VARCHAR(50) | Primary key, unique trace identifier |
| session_id | VARCHAR(100) | Conversation session identifier |
| root_span_id | VARCHAR(50) | ID of the root span |
| feature | VARCHAR(50) | Agent/Copilot/Chat/Workflow |
| status | VARCHAR(50) | Success/Error/InProgress/Cancelled |
| start_time | TIMESTAMPTZ | When the trace started |
| end_time | TIMESTAMPTZ | When the trace ended (nullable) |
| total_duration_ms | BIGINT | Total duration in milliseconds |
| user_id | VARCHAR(100) | User identifier (nullable) |
| tenant_id | VARCHAR(100) | Tenant identifier (nullable) |
| user_input | TEXT | Original user input |
| final_response | TEXT | Final agent response |
| total_activities | INT | Count of activities |
| successful_activities | INT | Count of successful activities |
| failed_activities | INT | Count of failed activities |
| total_tokens_used | INT | Total LLM tokens consumed |
| estimated_cost_usd | DECIMAL(18,6) | Estimated cost in USD |
| summary_json | JSONB | Pre-computed summary statistics |
| error_json | JSONB | Error details if failed |
| metadata_json | JSONB | Additional metadata |
| created_at | TIMESTAMPTZ | Record creation time |

### activities

Individual spans/operations within a trace.

| Column | Type | Description |
|--------|------|-------------|
| id | VARCHAR(50) | Primary key, unique activity identifier |
| trace_id | VARCHAR(50) | Foreign key to traces |
| span_id | VARCHAR(50) | OpenTelemetry span ID |
| parent_span_id | VARCHAR(50) | Parent span ID (for hierarchy) |
| session_id | VARCHAR(100) | Conversation session identifier |
| name | VARCHAR(500) | Human-readable activity name |
| feature | VARCHAR(50) | Feature type |
| event_type | VARCHAR(50) | ActivityType enum value |
| status | VARCHAR(50) | ActivityStatus enum value |
| level | VARCHAR(50) | ActivityLevel enum value |
| start_time | TIMESTAMPTZ | When the activity started |
| end_time | TIMESTAMPTZ | When the activity ended |
| duration_ms | BIGINT | Duration in milliseconds |
| user_id | VARCHAR(100) | User identifier |
| tenant_id | VARCHAR(100) | Tenant identifier |
| arguments_json | JSONB | Input arguments |
| response_json | JSONB | Output/response |
| metadata_json | JSONB | Operation-specific metadata |
| error_json | JSONB | Error details if failed |
| created_at | TIMESTAMPTZ | Record creation time |

### trace_tags

Key-value tags for traces.

| Column | Type | Description |
|--------|------|-------------|
| trace_id | VARCHAR(50) | Part of composite PK, FK to traces |
| key | VARCHAR(200) | Tag key |
| value | VARCHAR(2000) | Tag value |

### activity_tags

Key-value tags for activities.

| Column | Type | Description |
|--------|------|-------------|
| activity_id | VARCHAR(50) | Part of composite PK, FK to activities |
| key | VARCHAR(200) | Tag key |
| value | VARCHAR(2000) | Tag value |

### activity_metrics

Numeric metrics for activities.

| Column | Type | Description |
|--------|------|-------------|
| activity_id | VARCHAR(50) | Part of composite PK, FK to activities |
| key | VARCHAR(200) | Metric name |
| value | DOUBLE PRECISION | Metric value |

## Indexes

### Primary Indexes

```sql
-- Traces
CREATE INDEX ix_traces_session_id ON traces(session_id);
CREATE INDEX ix_traces_start_time ON traces(start_time DESC);
CREATE INDEX ix_traces_user_time ON traces(user_id, start_time DESC);
CREATE INDEX ix_traces_tenant_time ON traces(tenant_id, start_time DESC);
CREATE INDEX ix_traces_status ON traces(status);
CREATE INDEX ix_traces_feature ON traces(feature);

-- Activities
CREATE INDEX ix_activities_trace_id ON activities(trace_id);
CREATE INDEX ix_activities_session_id ON activities(session_id);
CREATE INDEX ix_activities_start_time ON activities(start_time DESC);
CREATE INDEX ix_activities_event_type ON activities(event_type);
CREATE INDEX ix_activities_status ON activities(status);
```

### Specialized Indexes

```sql
-- For error monitoring dashboards
CREATE INDEX ix_traces_errors ON traces(start_time DESC) 
    WHERE status = 'Error';

-- For LLM analytics
CREATE INDEX ix_activities_llm ON activities(start_time DESC) 
    WHERE event_type IN ('LLMGeneration', 'LLMPromptPreparation');

-- For tool usage analytics
CREATE INDEX ix_activities_tools ON activities(start_time DESC) 
    WHERE event_type IN ('ToolCalling', 'ToolResult');

-- For tag-based queries
CREATE INDEX ix_trace_tags_key_value ON trace_tags(key, value);
CREATE INDEX ix_activity_tags_key_value ON activity_tags(key, value);
```

## Common Queries

### Get Trace with Activities

```sql
SELECT t.*, 
       array_agg(a.* ORDER BY a.start_time) as activities
FROM traces t
LEFT JOIN activities a ON a.trace_id = t.trace_id
WHERE t.trace_id = 'trace_id_here'
GROUP BY t.trace_id;
```

### Search Traces by Time Range

```sql
SELECT *
FROM traces
WHERE start_time >= '2024-01-01' 
  AND start_time < '2024-01-02'
  AND status = 'Error'
ORDER BY start_time DESC
LIMIT 100;
```

### Get User Activity Summary

```sql
SELECT 
    user_id,
    COUNT(*) as total_traces,
    COUNT(*) FILTER (WHERE status = 'Success') as successful,
    AVG(total_duration_ms) as avg_duration,
    SUM(total_tokens_used) as total_tokens,
    SUM(estimated_cost_usd) as total_cost
FROM traces
WHERE start_time >= NOW() - INTERVAL '7 days'
GROUP BY user_id
ORDER BY total_traces DESC;
```

### Get Activity Type Distribution

```sql
SELECT 
    event_type,
    COUNT(*) as count,
    AVG(duration_ms) as avg_duration,
    COUNT(*) FILTER (WHERE status = 'Error') as errors
FROM activities
WHERE start_time >= NOW() - INTERVAL '24 hours'
GROUP BY event_type
ORDER BY count DESC;
```

### Get Hourly Statistics

```sql
SELECT 
    date_trunc('hour', start_time) as hour,
    COUNT(*) as trace_count,
    AVG(total_duration_ms) as avg_duration,
    PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY total_duration_ms) as p95,
    SUM(total_tokens_used) as total_tokens
FROM traces
WHERE start_time >= NOW() - INTERVAL '24 hours'
GROUP BY date_trunc('hour', start_time)
ORDER BY hour DESC;
```

## Partitioning (High-Volume)

For high-volume deployments, use time-based partitioning:

```sql
-- Create partitioned table
CREATE TABLE traces_partitioned (
    LIKE traces INCLUDING ALL
) PARTITION BY RANGE (start_time);

-- Create monthly partitions
CREATE TABLE traces_2024_01 PARTITION OF traces_partitioned
    FOR VALUES FROM ('2024-01-01') TO ('2024-02-01');

CREATE TABLE traces_2024_02 PARTITION OF traces_partitioned
    FOR VALUES FROM ('2024-02-01') TO ('2024-03-01');
```

## Data Retention

### Automatic Cleanup Function

```sql
CREATE OR REPLACE FUNCTION cleanup_old_traces(retention_days INT)
RETURNS INTEGER AS $$
DECLARE
    deleted_count INTEGER;
BEGIN
    DELETE FROM traces 
    WHERE start_time < NOW() - (retention_days || ' days')::INTERVAL;
    
    GET DIAGNOSTICS deleted_count = ROW_COUNT;
    
    RETURN deleted_count;
END;
$$ LANGUAGE plpgsql;
```

### Scheduled Cleanup

```sql
-- Run daily via pg_cron or application scheduler
SELECT cleanup_old_traces(30);
```

## Redis Cache Schema

For caching frequently accessed data:

```
agent_trace:trace:{trace_id}      # Full trace JSON
agent_trace:session:{session_id}:activities  # Recent activities list
agent_trace:active:{trace_id}     # Active trace metadata
agent_trace:active_traces         # Set of active trace IDs
agent_trace:updates:{session_id}  # Pub/sub channel for updates
```

## Elasticsearch Index (Optional)

For advanced search capabilities:

```json
{
  "mappings": {
    "properties": {
      "trace_id": { "type": "keyword" },
      "session_id": { "type": "keyword" },
      "user_id": { "type": "keyword" },
      "tenant_id": { "type": "keyword" },
      "feature": { "type": "keyword" },
      "status": { "type": "keyword" },
      "start_time": { "type": "date" },
      "end_time": { "type": "date" },
      "duration_ms": { "type": "long" },
      "user_input": { "type": "text" },
      "final_response": { "type": "text" },
      "total_tokens": { "type": "integer" },
      "estimated_cost": { "type": "float" },
      "error_message": { "type": "text" },
      "tags": { "type": "object", "enabled": false },
      "activities": {
        "type": "nested",
        "properties": {
          "event_type": { "type": "keyword" },
          "name": { "type": "text" },
          "duration_ms": { "type": "long" }
        }
      }
    }
  }
}
```

## Migration Guide

### From Version 1.0 to 2.0

```sql
-- Add new columns
ALTER TABLE traces ADD COLUMN total_activities INT DEFAULT 0;
ALTER TABLE traces ADD COLUMN estimated_cost_usd DECIMAL(18,6) DEFAULT 0;

-- Backfill data
UPDATE traces t
SET total_activities = (
    SELECT COUNT(*) FROM activities a WHERE a.trace_id = t.trace_id
);

-- Add new indexes
CREATE INDEX ix_traces_created_at ON traces(created_at DESC);
```

## Backup Strategy

```bash
# Daily backup
pg_dump -Fc agent_tracing > backup_$(date +%Y%m%d).dump

# Restore
pg_restore -d agent_tracing backup_20240101.dump

# For large databases, use parallel backup
pg_dump -Fc -j 4 agent_tracing > backup.dump
```
