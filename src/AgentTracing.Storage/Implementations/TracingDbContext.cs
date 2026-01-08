using AgentTracing.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using System.Text.Json;

namespace AgentTracing.Storage.Implementations;

/// <summary>
/// Entity Framework DbContext for trace storage
/// </summary>
public class TracingDbContext : DbContext
{
    public TracingDbContext(DbContextOptions<TracingDbContext> options)
        : base(options)
    {
    }

    public DbSet<ActivityEntity> Activities { get; set; } = null!;
    public DbSet<TraceEntity> Traces { get; set; } = null!;
    public DbSet<TraceTagEntity> TraceTags { get; set; } = null!;
    public DbSet<ActivityTagEntity> ActivityTags { get; set; } = null!;
    public DbSet<ActivityMetricEntity> ActivityMetrics { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Activity entity
        modelBuilder.Entity<ActivityEntity>(entity =>
        {
            entity.ToTable("activities");
            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id).HasColumnName("id").HasMaxLength(50);
            entity.Property(e => e.TraceId).HasColumnName("trace_id").HasMaxLength(50).IsRequired();
            entity.Property(e => e.SpanId).HasColumnName("span_id").HasMaxLength(50).IsRequired();
            entity.Property(e => e.ParentSpanId).HasColumnName("parent_span_id").HasMaxLength(50);
            entity.Property(e => e.SessionId).HasColumnName("session_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(500).IsRequired();
            
            entity.Property(e => e.Feature).HasColumnName("feature")
                .HasConversion(new EnumToStringConverter<FeatureType>())
                .HasMaxLength(50);
            
            entity.Property(e => e.EventType).HasColumnName("event_type")
                .HasConversion(new EnumToStringConverter<ActivityType>())
                .HasMaxLength(50);
            
            entity.Property(e => e.Status).HasColumnName("status")
                .HasConversion(new EnumToStringConverter<ActivityStatus>())
                .HasMaxLength(50);
            
            entity.Property(e => e.Level).HasColumnName("level")
                .HasConversion(new EnumToStringConverter<ActivityLevel>())
                .HasMaxLength(50);

            entity.Property(e => e.StartTime).HasColumnName("start_time");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
            entity.Property(e => e.DurationMs).HasColumnName("duration_ms");

            entity.Property(e => e.UserId).HasColumnName("user_id").HasMaxLength(100);
            entity.Property(e => e.TenantId).HasColumnName("tenant_id").HasMaxLength(100);

            entity.Property(e => e.ArgumentsJson).HasColumnName("arguments_json").HasColumnType("jsonb");
            entity.Property(e => e.ResponseJson).HasColumnName("response_json").HasColumnType("jsonb");
            entity.Property(e => e.MetadataJson).HasColumnName("metadata_json").HasColumnType("jsonb");
            entity.Property(e => e.ErrorJson).HasColumnName("error_json").HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            // Indexes
            entity.HasIndex(e => e.TraceId).HasDatabaseName("ix_activities_trace_id");
            entity.HasIndex(e => e.SessionId).HasDatabaseName("ix_activities_session_id");
            entity.HasIndex(e => e.StartTime).HasDatabaseName("ix_activities_start_time");
            entity.HasIndex(e => new { e.UserId, e.StartTime }).HasDatabaseName("ix_activities_user_time");
            entity.HasIndex(e => new { e.TenantId, e.StartTime }).HasDatabaseName("ix_activities_tenant_time");
            entity.HasIndex(e => e.EventType).HasDatabaseName("ix_activities_event_type");
            entity.HasIndex(e => e.Status).HasDatabaseName("ix_activities_status");

            // Relationships
            entity.HasMany(e => e.Tags)
                .WithOne(t => t.Activity)
                .HasForeignKey(t => t.ActivityId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.Metrics)
                .WithOne(m => m.Activity)
                .HasForeignKey(m => m.ActivityId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure Trace entity
        modelBuilder.Entity<TraceEntity>(entity =>
        {
            entity.ToTable("traces");
            entity.HasKey(e => e.TraceId);

            entity.Property(e => e.TraceId).HasColumnName("trace_id").HasMaxLength(50);
            entity.Property(e => e.SessionId).HasColumnName("session_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.RootSpanId).HasColumnName("root_span_id").HasMaxLength(50);

            entity.Property(e => e.Feature).HasColumnName("feature")
                .HasConversion(new EnumToStringConverter<FeatureType>())
                .HasMaxLength(50);

            entity.Property(e => e.Status).HasColumnName("status")
                .HasConversion(new EnumToStringConverter<ActivityStatus>())
                .HasMaxLength(50);

            entity.Property(e => e.StartTime).HasColumnName("start_time");
            entity.Property(e => e.EndTime).HasColumnName("end_time");
            entity.Property(e => e.TotalDurationMs).HasColumnName("total_duration_ms");

            entity.Property(e => e.UserId).HasColumnName("user_id").HasMaxLength(100);
            entity.Property(e => e.TenantId).HasColumnName("tenant_id").HasMaxLength(100);

            entity.Property(e => e.UserInput).HasColumnName("user_input");
            entity.Property(e => e.FinalResponse).HasColumnName("final_response");

            entity.Property(e => e.TotalActivities).HasColumnName("total_activities");
            entity.Property(e => e.SuccessfulActivities).HasColumnName("successful_activities");
            entity.Property(e => e.FailedActivities).HasColumnName("failed_activities");
            entity.Property(e => e.TotalTokensUsed).HasColumnName("total_tokens_used");
            entity.Property(e => e.EstimatedCostUsd).HasColumnName("estimated_cost_usd").HasPrecision(18, 6);

            entity.Property(e => e.SummaryJson).HasColumnName("summary_json").HasColumnType("jsonb");
            entity.Property(e => e.ErrorJson).HasColumnName("error_json").HasColumnType("jsonb");
            entity.Property(e => e.MetadataJson).HasColumnName("metadata_json").HasColumnType("jsonb");

            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("CURRENT_TIMESTAMP");

            // Indexes
            entity.HasIndex(e => e.SessionId).HasDatabaseName("ix_traces_session_id");
            entity.HasIndex(e => e.StartTime).HasDatabaseName("ix_traces_start_time");
            entity.HasIndex(e => new { e.UserId, e.StartTime }).HasDatabaseName("ix_traces_user_time");
            entity.HasIndex(e => new { e.TenantId, e.StartTime }).HasDatabaseName("ix_traces_tenant_time");
            entity.HasIndex(e => e.Status).HasDatabaseName("ix_traces_status");
            entity.HasIndex(e => e.Feature).HasDatabaseName("ix_traces_feature");

            // Relationships
            entity.HasMany(e => e.Tags)
                .WithOne(t => t.Trace)
                .HasForeignKey(t => t.TraceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure Tag entities
        modelBuilder.Entity<ActivityTagEntity>(entity =>
        {
            entity.ToTable("activity_tags");
            entity.HasKey(e => new { e.ActivityId, e.Key });

            entity.Property(e => e.ActivityId).HasColumnName("activity_id").HasMaxLength(50);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(200);
            entity.Property(e => e.Value).HasColumnName("value").HasMaxLength(2000);

            entity.HasIndex(e => new { e.Key, e.Value }).HasDatabaseName("ix_activity_tags_key_value");
        });

        modelBuilder.Entity<TraceTagEntity>(entity =>
        {
            entity.ToTable("trace_tags");
            entity.HasKey(e => new { e.TraceId, e.Key });

            entity.Property(e => e.TraceId).HasColumnName("trace_id").HasMaxLength(50);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(200);
            entity.Property(e => e.Value).HasColumnName("value").HasMaxLength(2000);

            entity.HasIndex(e => new { e.Key, e.Value }).HasDatabaseName("ix_trace_tags_key_value");
        });

        // Configure Metric entity
        modelBuilder.Entity<ActivityMetricEntity>(entity =>
        {
            entity.ToTable("activity_metrics");
            entity.HasKey(e => new { e.ActivityId, e.Key });

            entity.Property(e => e.ActivityId).HasColumnName("activity_id").HasMaxLength(50);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(200);
            entity.Property(e => e.Value).HasColumnName("value");

            entity.HasIndex(e => e.Key).HasDatabaseName("ix_activity_metrics_key");
        });
    }
}

// Entity classes
public class ActivityEntity
{
    public string Id { get; set; } = string.Empty;
    public string TraceId { get; set; } = string.Empty;
    public string SpanId { get; set; } = string.Empty;
    public string? ParentSpanId { get; set; }
    public string SessionId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FeatureType Feature { get; set; }
    public ActivityType EventType { get; set; }
    public ActivityStatus Status { get; set; }
    public ActivityLevel Level { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public long? DurationMs { get; set; }
    public string? UserId { get; set; }
    public string? TenantId { get; set; }
    public string? ArgumentsJson { get; set; }
    public string? ResponseJson { get; set; }
    public string? MetadataJson { get; set; }
    public string? ErrorJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<ActivityTagEntity> Tags { get; set; } = new();
    public List<ActivityMetricEntity> Metrics { get; set; } = new();
}

public class TraceEntity
{
    public string TraceId { get; set; } = string.Empty;
    public string SessionId { get; set; } = string.Empty;
    public string? RootSpanId { get; set; }
    public FeatureType Feature { get; set; }
    public ActivityStatus Status { get; set; }
    public DateTimeOffset StartTime { get; set; }
    public DateTimeOffset? EndTime { get; set; }
    public long? TotalDurationMs { get; set; }
    public string? UserId { get; set; }
    public string? TenantId { get; set; }
    public string? UserInput { get; set; }
    public string? FinalResponse { get; set; }
    public int TotalActivities { get; set; }
    public int SuccessfulActivities { get; set; }
    public int FailedActivities { get; set; }
    public int TotalTokensUsed { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public string? SummaryJson { get; set; }
    public string? ErrorJson { get; set; }
    public string? MetadataJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public List<TraceTagEntity> Tags { get; set; } = new();
}

public class ActivityTagEntity
{
    public string ActivityId { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public ActivityEntity? Activity { get; set; }
}

public class TraceTagEntity
{
    public string TraceId { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public TraceEntity? Trace { get; set; }
}

public class ActivityMetricEntity
{
    public string ActivityId { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public double Value { get; set; }
    public ActivityEntity? Activity { get; set; }
}
