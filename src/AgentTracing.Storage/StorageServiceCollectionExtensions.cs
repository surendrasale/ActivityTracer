using AgentTracing.Core.Abstractions;
using AgentTracing.Storage.Abstractions;
using AgentTracing.Storage.Implementations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AgentTracing.Storage;

/// <summary>
/// Extension methods for registering storage services
/// </summary>
public static class StorageServiceCollectionExtensions
{
    /// <summary>
    /// Adds PostgreSQL storage for traces
    /// </summary>
    public static IServiceCollection AddPostgreSqlTraceStorage(
        this IServiceCollection services,
        string connectionString,
        Action<DbContextOptionsBuilder>? configureDbContext = null)
    {
        services.AddDbContextFactory<TracingDbContext>(options =>
        {
            options.UseNpgsql(connectionString, npgsqlOptions =>
            {
                npgsqlOptions.EnableRetryOnFailure(3);
                npgsqlOptions.CommandTimeout(30);
            });

            configureDbContext?.Invoke(options);
        });

        services.AddScoped<ITraceRepository, PostgreSqlTraceRepository>();
        services.AddScoped<ITraceStore, PostgreSqlTraceRepository>();

        return services;
    }

    /// <summary>
    /// Adds in-memory storage for traces (for testing/development)
    /// </summary>
    public static IServiceCollection AddInMemoryTraceStorage(this IServiceCollection services)
    {
        services.AddSingleton<InMemoryTraceRepository>();
        services.AddSingleton<ITraceRepository>(sp => sp.GetRequiredService<InMemoryTraceRepository>());
        services.AddSingleton<ITraceStore>(sp => sp.GetRequiredService<InMemoryTraceRepository>());

        return services;
    }

    /// <summary>
    /// Adds Redis caching for traces
    /// </summary>
    public static IServiceCollection AddRedisTraceCache(
        this IServiceCollection services,
        string connectionString)
    {
        services.Configure<AgentTracingOptions>(options =>
        {
            options.Storage.RedisConnectionString = connectionString;
        });

        services.AddSingleton<ITraceCache, RedisTraceCache>();

        return services;
    }

    /// <summary>
    /// Adds background service for cleaning up old traces
    /// </summary>
    public static IServiceCollection AddTraceCleanupService(
        this IServiceCollection services,
        int retentionDays = 30,
        int cleanupIntervalHours = 24)
    {
        services.AddHostedService(sp =>
        {
            var repository = sp.GetRequiredService<ITraceRepository>();
            var logger = sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<TraceCleanupService>>();
            return new TraceCleanupService(repository, logger, retentionDays, cleanupIntervalHours);
        });

        return services;
    }
}

/// <summary>
/// Background service for cleaning up old traces
/// </summary>
public class TraceCleanupService : Microsoft.Extensions.Hosting.BackgroundService
{
    private readonly ITraceRepository _repository;
    private readonly Microsoft.Extensions.Logging.ILogger<TraceCleanupService> _logger;
    private readonly int _retentionDays;
    private readonly TimeSpan _interval;

    public TraceCleanupService(
        ITraceRepository repository,
        Microsoft.Extensions.Logging.ILogger<TraceCleanupService> logger,
        int retentionDays,
        int cleanupIntervalHours)
    {
        _repository = repository;
        _logger = logger;
        _retentionDays = retentionDays;
        _interval = TimeSpan.FromHours(cleanupIntervalHours);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var cutoffDate = DateTimeOffset.UtcNow.AddDays(-_retentionDays);
                var deletedCount = await _repository.DeleteOldTracesAsync(cutoffDate, stoppingToken);

                if (deletedCount > 0)
                {
                    _logger.LogInformation(
                        "Trace cleanup completed. Deleted {Count} traces older than {Days} days",
                        deletedCount, _retentionDays);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during trace cleanup");
            }

            await Task.Delay(_interval, stoppingToken);
        }
    }
}
