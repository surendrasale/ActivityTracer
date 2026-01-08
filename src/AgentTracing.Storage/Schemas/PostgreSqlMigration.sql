-- Agent Tracing Database Schema for PostgreSQL
-- Version: 1.0.0
-- Description: Creates tables for storing agent activities and traces

-- Enable required extensions
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- ============================================
-- TRACES TABLE
-- Main table for storing trace metadata
-- ============================================
CREATE TABLE IF NOT EXISTS traces (
    trace_id VARCHAR(50) PRIMARY KEY,
    session_id VARCHAR(100) NOT NULL,
    root_span_id VARCHAR(50),
    feature VARCHAR(50) NOT NULL,
    status VARCHAR(50) NOT NULL,
    start_time TIMESTAMPTZ NOT NULL,
    end_time TIMESTAMPTZ,
    total_duration_ms BIGINT,
    user_id VARCHAR(100),
    tenant_id VARCHAR(100),
    user_input TEXT,
    final_response TEXT,
    total_activities INT DEFAULT 0,
    successful_activities INT DEFAULT 0,
    failed_activities INT DEFAULT 0,
    total_tokens_used INT DEFAULT 0,
    estimated_cost_usd DECIMAL(18, 6) DEFAULT 0,
    summary_json JSONB,
    error_json JSONB,
    metadata_json JSONB,
    created_at TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP
);

-- Indexes for traces
CREATE INDEX IF NOT EXISTS ix_traces_session_id ON traces(session_id);
CREATE INDEX IF NOT EXISTS ix_traces_start_time ON traces(start_time DESC);
CREATE INDEX IF NOT EXISTS ix_traces_user_time ON traces(user_id, start_time DESC);
CREATE INDEX IF NOT EXISTS ix_traces_tenant_time ON traces(tenant_id, start_time DESC);
CREATE INDEX IF NOT EXISTS ix_traces_status ON traces(status);
CREATE INDEX IF NOT EXISTS ix_traces_feature ON traces(feature);
CREATE INDEX IF NOT EXISTS ix_traces_created_at ON traces(created_at DESC);

-- Partial index for failed traces (useful for error monitoring)
CREATE INDEX IF NOT EXISTS ix_traces_errors ON traces(start_time DESC) 
    WHERE status = 'Error';

-- ============================================
-- ACTIVITIES TABLE
-- Stores individual spans/activities within traces
-- ============================================
CREATE TABLE IF NOT EXISTS activities (
    id VARCHAR(50) PRIMARY KEY,
    trace_id VARCHAR(50) NOT NULL,
    span_id VARCHAR(50) NOT NULL,
    parent_span_id VARCHAR(50),
    session_id VARCHAR(100) NOT NULL,
    name VARCHAR(500) NOT NULL,
    feature VARCHAR(50) NOT NULL,
    event_type VARCHAR(50) NOT NULL,
    status VARCHAR(50) NOT NULL,
    level VARCHAR(50) NOT NULL,
    start_time TIMESTAMPTZ NOT NULL,
    end_time TIMESTAMPTZ,
    duration_ms BIGINT,
    user_id VARCHAR(100),
    tenant_id VARCHAR(100),
    arguments_json JSONB,
    response_json JSONB,
    metadata_json JSONB,
    error_json JSONB,
    created_at TIMESTAMPTZ DEFAULT CURRENT_TIMESTAMP
);

-- Indexes for activities
CREATE INDEX IF NOT EXISTS ix_activities_trace_id ON activities(trace_id);
CREATE INDEX IF NOT EXISTS ix_activities_session_id ON activities(session_id);
CREATE INDEX IF NOT EXISTS ix_activities_start_time ON activities(start_time DESC);
CREATE INDEX IF NOT EXISTS ix_activities_user_time ON activities(user_id, start_time DESC);
CREATE INDEX IF NOT EXISTS ix_activities_tenant_time ON activities(tenant_id, start_time DESC);
CREATE INDEX IF NOT EXISTS ix_activities_event_type ON activities(event_type);
CREATE INDEX IF NOT EXISTS ix_activities_status ON activities(status);
CREATE INDEX IF NOT EXISTS ix_activities_span_id ON activities(span_id);
CREATE INDEX IF NOT EXISTS ix_activities_parent_span_id ON activities(parent_span_id);

-- Partial index for LLM operations (common query pattern)
CREATE INDEX IF NOT EXISTS ix_activities_llm ON activities(start_time DESC) 
    WHERE event_type IN ('LLMGeneration', 'LLMPromptPreparation');

-- Partial index for tool executions
CREATE INDEX IF NOT EXISTS ix_activities_tools ON activities(start_time DESC) 
    WHERE event_type IN ('ToolCalling', 'ToolResult');

-- ============================================
-- TRACE TAGS TABLE
-- Stores key-value tags for traces
-- ============================================
CREATE TABLE IF NOT EXISTS trace_tags (
    trace_id VARCHAR(50) NOT NULL,
    key VARCHAR(200) NOT NULL,
    value VARCHAR(2000),
    PRIMARY KEY (trace_id, key),
    FOREIGN KEY (trace_id) REFERENCES traces(trace_id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_trace_tags_key_value ON trace_tags(key, value);

-- ============================================
-- ACTIVITY TAGS TABLE
-- Stores key-value tags for activities
-- ============================================
CREATE TABLE IF NOT EXISTS activity_tags (
    activity_id VARCHAR(50) NOT NULL,
    key VARCHAR(200) NOT NULL,
    value VARCHAR(2000),
    PRIMARY KEY (activity_id, key),
    FOREIGN KEY (activity_id) REFERENCES activities(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_activity_tags_key_value ON activity_tags(key, value);

-- ============================================
-- ACTIVITY METRICS TABLE
-- Stores numeric metrics for activities
-- ============================================
CREATE TABLE IF NOT EXISTS activity_metrics (
    activity_id VARCHAR(50) NOT NULL,
    key VARCHAR(200) NOT NULL,
    value DOUBLE PRECISION NOT NULL,
    PRIMARY KEY (activity_id, key),
    FOREIGN KEY (activity_id) REFERENCES activities(id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS ix_activity_metrics_key ON activity_metrics(key);

-- ============================================
-- PARTITIONING (Optional - for high-volume deployments)
-- Uncomment and modify for time-based partitioning
-- ============================================

-- For PostgreSQL 12+, you can use native partitioning:
-- 
-- CREATE TABLE activities_partitioned (
--     LIKE activities INCLUDING ALL
-- ) PARTITION BY RANGE (start_time);
-- 
-- CREATE TABLE activities_2024_01 PARTITION OF activities_partitioned
--     FOR VALUES FROM ('2024-01-01') TO ('2024-02-01');
-- 
-- CREATE TABLE activities_2024_02 PARTITION OF activities_partitioned
--     FOR VALUES FROM ('2024-02-01') TO ('2024-03-01');

-- ============================================
-- DATA RETENTION POLICY
-- Function to clean up old data
-- ============================================
CREATE OR REPLACE FUNCTION cleanup_old_traces(retention_days INT)
RETURNS INTEGER AS $$
DECLARE
    deleted_count INTEGER;
BEGIN
    -- Delete old traces (cascades to related tables)
    DELETE FROM traces 
    WHERE start_time < NOW() - (retention_days || ' days')::INTERVAL;
    
    GET DIAGNOSTICS deleted_count = ROW_COUNT;
    
    -- Delete orphaned activities (shouldn't happen with FK cascade, but just in case)
    DELETE FROM activities 
    WHERE start_time < NOW() - (retention_days || ' days')::INTERVAL
    AND trace_id NOT IN (SELECT trace_id FROM traces);
    
    RETURN deleted_count;
END;
$$ LANGUAGE plpgsql;

-- ============================================
-- STATISTICS VIEWS
-- Pre-computed views for common analytics
-- ============================================

-- Hourly statistics view
CREATE OR REPLACE VIEW v_hourly_stats AS
SELECT 
    date_trunc('hour', start_time) as hour,
    feature,
    COUNT(*) as trace_count,
    COUNT(*) FILTER (WHERE status = 'Success') as success_count,
    COUNT(*) FILTER (WHERE status = 'Error') as error_count,
    AVG(total_duration_ms) as avg_duration_ms,
    PERCENTILE_CONT(0.50) WITHIN GROUP (ORDER BY total_duration_ms) as p50_duration_ms,
    PERCENTILE_CONT(0.95) WITHIN GROUP (ORDER BY total_duration_ms) as p95_duration_ms,
    PERCENTILE_CONT(0.99) WITHIN GROUP (ORDER BY total_duration_ms) as p99_duration_ms,
    SUM(total_tokens_used) as total_tokens,
    SUM(estimated_cost_usd) as total_cost
FROM traces
WHERE start_time >= NOW() - INTERVAL '7 days'
GROUP BY date_trunc('hour', start_time), feature
ORDER BY hour DESC;

-- User activity summary view
CREATE OR REPLACE VIEW v_user_activity AS
SELECT 
    user_id,
    tenant_id,
    COUNT(*) as total_traces,
    COUNT(*) FILTER (WHERE status = 'Success') as successful_traces,
    AVG(total_duration_ms) as avg_duration_ms,
    SUM(total_tokens_used) as total_tokens,
    SUM(estimated_cost_usd) as total_cost,
    MAX(start_time) as last_activity
FROM traces
WHERE user_id IS NOT NULL
GROUP BY user_id, tenant_id;

-- Activity type distribution view
CREATE OR REPLACE VIEW v_activity_distribution AS
SELECT 
    event_type,
    feature,
    COUNT(*) as count,
    AVG(duration_ms) as avg_duration_ms,
    COUNT(*) FILTER (WHERE status = 'Error') as error_count
FROM activities
WHERE start_time >= NOW() - INTERVAL '24 hours'
GROUP BY event_type, feature
ORDER BY count DESC;

-- ============================================
-- COMMENTS
-- ============================================
COMMENT ON TABLE traces IS 'Stores complete trace records for agent interactions';
COMMENT ON TABLE activities IS 'Stores individual spans/activities within traces';
COMMENT ON TABLE trace_tags IS 'Stores key-value tags associated with traces';
COMMENT ON TABLE activity_tags IS 'Stores key-value tags associated with activities';
COMMENT ON TABLE activity_metrics IS 'Stores numeric metrics associated with activities';
COMMENT ON FUNCTION cleanup_old_traces IS 'Removes traces older than specified retention period';
