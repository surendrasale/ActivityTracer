using AgentTracing.Core.Abstractions;
using AgentTracing.Core.Models;
using AgentTracing.Storage.Implementations;
using FluentAssertions;
using Xunit;

namespace AgentTracing.Tests.Integration;

public class InMemoryRepositoryTests
{
    private readonly InMemoryTraceRepository _repository;

    public InMemoryRepositoryTests()
    {
        _repository = new InMemoryTraceRepository();
    }

    [Fact]
    public async Task SaveActivityAsync_ShouldStoreActivity()
    {
        var activity = new AgentActivity
        {
            Id = "activity1",
            TraceId = "trace1",
            SessionId = "session1",
            Name = "Test Activity"
        };

        await _repository.SaveActivityAsync(activity);

        var activities = await _repository.GetActivitiesByTraceAsync("trace1");
        activities.Should().ContainSingle();
        activities[0].Name.Should().Be("Test Activity");
    }

    [Fact]
    public async Task SaveActivitiesBatchAsync_ShouldStoreAllActivities()
    {
        var activities = new[]
        {
            new AgentActivity { Id = "a1", TraceId = "trace1", SessionId = "s1", Name = "Activity 1" },
            new AgentActivity { Id = "a2", TraceId = "trace1", SessionId = "s1", Name = "Activity 2" },
            new AgentActivity { Id = "a3", TraceId = "trace1", SessionId = "s1", Name = "Activity 3" }
        };

        await _repository.SaveActivitiesBatchAsync(activities);

        var result = await _repository.GetActivitiesByTraceAsync("trace1");
        result.Should().HaveCount(3);
    }

    [Fact]
    public async Task SaveTraceAsync_ShouldStoreTrace()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            SessionId = "session1",
            Feature = FeatureType.Agent,
            Status = ActivityStatus.Success,
            StartTime = DateTimeOffset.UtcNow
        };

        await _repository.SaveTraceAsync(trace);

        var result = await _repository.GetTraceAsync("trace1");
        result.Should().NotBeNull();
        result!.SessionId.Should().Be("session1");
        result.Feature.Should().Be(FeatureType.Agent);
    }

    [Fact]
    public async Task GetActivitiesBySessionAsync_ShouldReturnSessionActivities()
    {
        var activities = new[]
        {
            new AgentActivity { Id = "a1", TraceId = "t1", SessionId = "session1", Name = "Activity 1" },
            new AgentActivity { Id = "a2", TraceId = "t2", SessionId = "session1", Name = "Activity 2" },
            new AgentActivity { Id = "a3", TraceId = "t3", SessionId = "session2", Name = "Activity 3" }
        };

        await _repository.SaveActivitiesBatchAsync(activities);

        var result = await _repository.GetActivitiesBySessionAsync("session1");
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(a => a.SessionId.Should().Be("session1"));
    }

    [Fact]
    public async Task GetTracesByUserAsync_ShouldReturnUserTraces()
    {
        var traces = new[]
        {
            new AgentTrace 
            { 
                TraceId = "t1", 
                SessionId = "s1", 
                UserContext = new UserContext { UserId = "user1" },
                StartTime = DateTimeOffset.UtcNow 
            },
            new AgentTrace 
            { 
                TraceId = "t2", 
                SessionId = "s2", 
                UserContext = new UserContext { UserId = "user1" },
                StartTime = DateTimeOffset.UtcNow.AddMinutes(-1)
            },
            new AgentTrace 
            { 
                TraceId = "t3", 
                SessionId = "s3", 
                UserContext = new UserContext { UserId = "user2" },
                StartTime = DateTimeOffset.UtcNow
            }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var result = await _repository.GetTracesByUserAsync("user1");
        result.Should().HaveCount(2);
        result.Should().AllSatisfy(t => t.UserContext!.UserId.Should().Be("user1"));
    }

    [Fact]
    public async Task SearchTracesAsync_ShouldFilterByStatus()
    {
        var traces = new[]
        {
            new AgentTrace { TraceId = "t1", SessionId = "s1", Status = ActivityStatus.Success, StartTime = DateTimeOffset.UtcNow },
            new AgentTrace { TraceId = "t2", SessionId = "s2", Status = ActivityStatus.Error, StartTime = DateTimeOffset.UtcNow },
            new AgentTrace { TraceId = "t3", SessionId = "s3", Status = ActivityStatus.Success, StartTime = DateTimeOffset.UtcNow }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var result = await _repository.SearchTracesAsync(new TraceSearchQuery
        {
            Status = ActivityStatus.Success
        });

        result.Traces.Should().HaveCount(2);
        result.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task SearchTracesAsync_ShouldFilterByFeature()
    {
        var traces = new[]
        {
            new AgentTrace { TraceId = "t1", SessionId = "s1", Feature = FeatureType.Agent, StartTime = DateTimeOffset.UtcNow },
            new AgentTrace { TraceId = "t2", SessionId = "s2", Feature = FeatureType.Copilot, StartTime = DateTimeOffset.UtcNow },
            new AgentTrace { TraceId = "t3", SessionId = "s3", Feature = FeatureType.Agent, StartTime = DateTimeOffset.UtcNow }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var result = await _repository.SearchTracesAsync(new TraceSearchQuery
        {
            Feature = FeatureType.Agent
        });

        result.Traces.Should().HaveCount(2);
    }

    [Fact]
    public async Task SearchTracesAsync_ShouldFilterByTimeRange()
    {
        var now = DateTimeOffset.UtcNow;
        var traces = new[]
        {
            new AgentTrace { TraceId = "t1", SessionId = "s1", StartTime = now.AddHours(-2) },
            new AgentTrace { TraceId = "t2", SessionId = "s2", StartTime = now.AddHours(-1) },
            new AgentTrace { TraceId = "t3", SessionId = "s3", StartTime = now }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var result = await _repository.SearchTracesAsync(new TraceSearchQuery
        {
            FromTime = now.AddMinutes(-90),
            ToTime = now.AddMinutes(10)
        });

        result.Traces.Should().HaveCount(2);
    }

    [Fact]
    public async Task SearchTracesAsync_ShouldPaginate()
    {
        for (int i = 0; i < 25; i++)
        {
            await _repository.SaveTraceAsync(new AgentTrace
            {
                TraceId = $"trace{i}",
                SessionId = $"session{i}",
                StartTime = DateTimeOffset.UtcNow.AddMinutes(-i)
            });
        }

        var page1 = await _repository.SearchTracesAsync(new TraceSearchQuery
        {
            Page = 1,
            PageSize = 10
        });

        var page2 = await _repository.SearchTracesAsync(new TraceSearchQuery
        {
            Page = 2,
            PageSize = 10
        });

        page1.Traces.Should().HaveCount(10);
        page1.TotalCount.Should().Be(25);
        page1.TotalPages.Should().Be(3);
        page1.HasMore.Should().BeTrue();

        page2.Traces.Should().HaveCount(10);
        page2.Page.Should().Be(2);
    }

    [Fact]
    public async Task DeleteOldTracesAsync_ShouldRemoveOldTraces()
    {
        var now = DateTimeOffset.UtcNow;
        var traces = new[]
        {
            new AgentTrace { TraceId = "t1", SessionId = "s1", StartTime = now.AddDays(-10) },
            new AgentTrace { TraceId = "t2", SessionId = "s2", StartTime = now.AddDays(-5) },
            new AgentTrace { TraceId = "t3", SessionId = "s3", StartTime = now }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var deleted = await _repository.DeleteOldTracesAsync(now.AddDays(-7));

        deleted.Should().Be(1);
        
        var remaining = await _repository.SearchTracesAsync(new TraceSearchQuery());
        remaining.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task GetStatisticsAsync_ShouldCalculateStats()
    {
        var now = DateTimeOffset.UtcNow;
        var traces = new[]
        {
            new AgentTrace 
            { 
                TraceId = "t1", 
                SessionId = "s1", 
                Feature = FeatureType.Agent,
                Status = ActivityStatus.Success,
                StartTime = now.AddMinutes(-30),
                EndTime = now.AddMinutes(-29)
            },
            new AgentTrace 
            { 
                TraceId = "t2", 
                SessionId = "s2", 
                Feature = FeatureType.Agent,
                Status = ActivityStatus.Success,
                StartTime = now.AddMinutes(-20),
                EndTime = now.AddMinutes(-19)
            },
            new AgentTrace 
            { 
                TraceId = "t3", 
                SessionId = "s3", 
                Feature = FeatureType.Copilot,
                Status = ActivityStatus.Error,
                StartTime = now.AddMinutes(-10),
                EndTime = now.AddMinutes(-9)
            }
        };

        foreach (var trace in traces)
        {
            await _repository.SaveTraceAsync(trace);
        }

        var stats = await _repository.GetStatisticsAsync(new TraceStatisticsQuery
        {
            FromTime = now.AddHours(-1),
            ToTime = now.AddMinutes(10)
        });

        stats.TotalTraces.Should().Be(3);
        stats.SuccessfulTraces.Should().Be(2);
        stats.FailedTraces.Should().Be(1);
        stats.SuccessRate.Should().BeApproximately(66.67, 0.1);
        stats.FeatureBreakdown.Should().ContainKey(FeatureType.Agent);
        stats.FeatureBreakdown[FeatureType.Agent].Should().Be(2);
    }
}
