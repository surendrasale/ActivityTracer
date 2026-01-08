using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentTracing.AspNetCore.Extensions;

/// <summary>
/// Extension methods for adding tracing API endpoints
/// </summary>
public static class EndpointRouteBuilderExtensions
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>
    /// Maps endpoints for querying traces and activities
    /// </summary>
    public static IEndpointRouteBuilder MapAgentTracingEndpoints(
        this IEndpointRouteBuilder endpoints,
        string prefix = "/api/tracing")
    {
        var group = endpoints.MapGroup(prefix)
            .WithTags("Agent Tracing");

        // Get trace by ID
        group.MapGet("/traces/{traceId}", async (
            string traceId,
            ITraceRepository repository) =>
        {
            var trace = await repository.GetTraceAsync(traceId);
            return trace != null ? Results.Ok(trace) : Results.NotFound();
        })
        .WithName("GetTrace")
        .WithSummary("Gets a trace by ID");

        // Get activities for a trace
        group.MapGet("/traces/{traceId}/activities", async (
            string traceId,
            ITraceRepository repository) =>
        {
            var activities = await repository.GetActivitiesByTraceAsync(traceId);
            return Results.Ok(activities);
        })
        .WithName("GetTraceActivities")
        .WithSummary("Gets all activities for a trace");

        // Search traces
        group.MapPost("/traces/search", async (
            TraceSearchQuery query,
            ITraceRepository repository) =>
        {
            var result = await repository.SearchTracesAsync(query);
            return Results.Ok(result);
        })
        .WithName("SearchTraces")
        .WithSummary("Searches traces with filters");

        // Get traces by session
        group.MapGet("/sessions/{sessionId}/activities", async (
            string sessionId,
            ITraceRepository repository) =>
        {
            var activities = await repository.GetActivitiesBySessionAsync(sessionId);
            return Results.Ok(activities);
        })
        .WithName("GetSessionActivities")
        .WithSummary("Gets activities for a session");

        // Get traces by user
        group.MapGet("/users/{userId}/traces", async (
            string userId,
            int? limit,
            ITraceRepository repository) =>
        {
            var traces = await repository.GetTracesByUserAsync(userId, limit ?? 100);
            return Results.Ok(traces);
        })
        .WithName("GetUserTraces")
        .WithSummary("Gets recent traces for a user");

        // Get statistics
        group.MapPost("/statistics", async (
            TraceStatisticsQuery query,
            ITraceRepository repository) =>
        {
            var stats = await repository.GetStatisticsAsync(query);
            return Results.Ok(stats);
        })
        .WithName("GetStatistics")
        .WithSummary("Gets trace statistics");

        // Get real-time stats (last 24 hours)
        group.MapGet("/statistics/realtime", async (
            ITraceRepository repository) =>
        {
            var query = new TraceStatisticsQuery
            {
                FromTime = DateTimeOffset.UtcNow.AddHours(-24),
                ToTime = DateTimeOffset.UtcNow,
                Granularity = TimeGranularity.Hour
            };
            var stats = await repository.GetStatisticsAsync(query);
            return Results.Ok(stats);
        })
        .WithName("GetRealtimeStatistics")
        .WithSummary("Gets statistics for the last 24 hours");

        return endpoints;
    }

    /// <summary>
    /// Maps health check endpoint for tracing
    /// </summary>
    public static IEndpointRouteBuilder MapTracingHealthEndpoint(
        this IEndpointRouteBuilder endpoints,
        string path = "/health/tracing")
    {
        endpoints.MapGet(path, async (IServiceProvider sp) =>
        {
            var result = new TracingHealthResult
            {
                Timestamp = DateTimeOffset.UtcNow
            };

            // Check tracer
            try
            {
                var tracer = sp.GetService<IAgentTracer>();
                result.TracerAvailable = tracer != null;
            }
            catch (Exception ex)
            {
                result.TracerError = ex.Message;
            }

            // Check repository
            try
            {
                var repository = sp.GetService<ITraceRepository>();
                result.RepositoryAvailable = repository != null;

                if (repository != null)
                {
                    // Quick connectivity test
                    var query = new TraceSearchQuery { Page = 1, PageSize = 1 };
                    await repository.SearchTracesAsync(query);
                    result.RepositoryConnected = true;
                }
            }
            catch (Exception ex)
            {
                result.RepositoryError = ex.Message;
            }

            result.Healthy = result.TracerAvailable && 
                            result.RepositoryAvailable && 
                            result.RepositoryConnected;

            return result.Healthy 
                ? Results.Ok(result) 
                : Results.Json(result, statusCode: 503);
        })
        .WithName("TracingHealth")
        .WithTags("Health")
        .WithSummary("Checks health of tracing infrastructure");

        return endpoints;
    }
}

/// <summary>
/// Health check result for tracing
/// </summary>
public class TracingHealthResult
{
    public bool Healthy { get; set; }
    public DateTimeOffset Timestamp { get; set; }
    public bool TracerAvailable { get; set; }
    public string? TracerError { get; set; }
    public bool RepositoryAvailable { get; set; }
    public bool RepositoryConnected { get; set; }
    public string? RepositoryError { get; set; }
}
