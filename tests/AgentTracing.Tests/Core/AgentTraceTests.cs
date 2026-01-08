using AgentTracing.Core.Models;
using FluentAssertions;
using Xunit;

namespace AgentTracing.Tests.Core;

public class AgentTraceTests
{
    [Fact]
    public void AgentTrace_TotalDurationMs_ShouldCalculateCorrectly()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            StartTime = DateTimeOffset.UtcNow.AddSeconds(-5),
            EndTime = DateTimeOffset.UtcNow
        };

        trace.TotalDurationMs.Should().BeGreaterOrEqualTo(5000);
    }

    [Fact]
    public void AgentTrace_TotalDurationMs_ShouldBeNullIfNotEnded()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            StartTime = DateTimeOffset.UtcNow
        };

        trace.TotalDurationMs.Should().BeNull();
    }

    [Fact]
    public void AgentTrace_CalculateSummary_ShouldCountActivities()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            Activities = new List<AgentActivity>
            {
                new() { Status = ActivityStatus.Success },
                new() { Status = ActivityStatus.Success },
                new() { Status = ActivityStatus.Error }
            }
        };

        trace.CalculateSummary();

        trace.Summary.Should().NotBeNull();
        trace.Summary!.TotalActivities.Should().Be(3);
        trace.Summary.SuccessfulActivities.Should().Be(2);
        trace.Summary.FailedActivities.Should().Be(1);
    }

    [Fact]
    public void AgentTrace_CalculateSummary_ShouldCountOperationTypes()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            Activities = new List<AgentActivity>
            {
                new() { EventType = ActivityType.LLMGeneration, Status = ActivityStatus.Success },
                new() { EventType = ActivityType.LLMGeneration, Status = ActivityStatus.Success },
                new() { EventType = ActivityType.ToolCalling, Status = ActivityStatus.Success },
                new() { EventType = ActivityType.MemoryRetrieve, Status = ActivityStatus.Success },
                new() { EventType = ActivityType.KnowledgeBaseQuery, Status = ActivityStatus.Success }
            }
        };

        trace.CalculateSummary();

        trace.Summary!.LLMOperationCount.Should().Be(2);
        trace.Summary.ToolExecutionCount.Should().Be(1);
        trace.Summary.MemoryOperationCount.Should().Be(1);
        trace.Summary.KnowledgeBaseQueryCount.Should().Be(1);
    }

    [Fact]
    public void AgentTrace_CalculateSummary_ShouldCalculateTimeBreakdown()
    {
        var now = DateTimeOffset.UtcNow;
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            StartTime = now,
            EndTime = now.AddSeconds(3),
            Activities = new List<AgentActivity>
            {
                new() 
                { 
                    EventType = ActivityType.LLMGeneration, 
                    StartTime = now, 
                    EndTime = now.AddSeconds(1),
                    Status = ActivityStatus.Success 
                },
                new() 
                { 
                    EventType = ActivityType.ToolCalling, 
                    StartTime = now.AddSeconds(1), 
                    EndTime = now.AddSeconds(2),
                    Status = ActivityStatus.Success 
                }
            }
        };

        trace.CalculateSummary();

        trace.Summary!.TimeBreakdown.Should().ContainKey("LLM");
        trace.Summary.TimeBreakdown["LLM"].Should().BeGreaterOrEqualTo(1000);
        trace.Summary.TimeBreakdown.Should().ContainKey("Tools");
        trace.Summary.TimeBreakdown["Tools"].Should().BeGreaterOrEqualTo(1000);
    }

    [Fact]
    public void AgentTrace_CalculateSummary_ShouldSumTokens()
    {
        var trace = new AgentTrace
        {
            TraceId = "trace1",
            Activities = new List<AgentActivity>
            {
                new() 
                { 
                    EventType = ActivityType.LLMGeneration, 
                    Status = ActivityStatus.Success,
                    Metadata = new Dictionary<string, object> { ["TotalTokens"] = 100 }
                },
                new() 
                { 
                    EventType = ActivityType.LLMGeneration, 
                    Status = ActivityStatus.Success,
                    Metadata = new Dictionary<string, object> { ["TotalTokens"] = 150 }
                }
            }
        };

        trace.CalculateSummary();

        trace.Summary!.TotalTokensUsed.Should().Be(250);
    }
}
