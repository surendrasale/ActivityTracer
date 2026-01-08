using AgentTracing.Core.Models;
using FluentAssertions;
using Xunit;

namespace AgentTracing.Tests.Core;

public class AgentActivityTests
{
    [Fact]
    public void AgentActivity_ShouldGenerateUniqueId()
    {
        var activity1 = new AgentActivity();
        var activity2 = new AgentActivity();

        activity1.Id.Should().NotBeNullOrEmpty();
        activity2.Id.Should().NotBeNullOrEmpty();
        activity1.Id.Should().NotBe(activity2.Id);
    }

    [Fact]
    public void AgentActivity_Complete_ShouldSetEndTimeAndStatus()
    {
        var activity = new AgentActivity
        {
            Status = ActivityStatus.InProgress
        };

        activity.Complete();

        activity.Status.Should().Be(ActivityStatus.Success);
        activity.EndTime.Should().NotBeNull();
        activity.DurationMs.Should().BeGreaterOrEqualTo(0);
    }

    [Fact]
    public void AgentActivity_Complete_WithResponse_ShouldSetResponse()
    {
        var activity = new AgentActivity();
        var response = new { message = "test response" };

        activity.Complete(response);

        activity.Response.Should().Be(response);
        activity.Status.Should().Be(ActivityStatus.Success);
    }

    [Fact]
    public void AgentActivity_Fail_WithException_ShouldSetErrorInfo()
    {
        var activity = new AgentActivity();
        var exception = new InvalidOperationException("Test error");

        activity.Fail(exception);

        activity.Status.Should().Be(ActivityStatus.Error);
        activity.Level.Should().Be(ActivityLevel.Error);
        activity.Error.Should().NotBeNull();
        activity.Error!.Message.Should().Be("Test error");
        activity.Error.ExceptionType.Should().Contain("InvalidOperationException");
    }

    [Fact]
    public void AgentActivity_Fail_WithMessage_ShouldSetErrorInfo()
    {
        var activity = new AgentActivity();

        activity.Fail("Error occurred", "ERR001");

        activity.Status.Should().Be(ActivityStatus.Error);
        activity.Error.Should().NotBeNull();
        activity.Error!.Message.Should().Be("Error occurred");
        activity.Error.Code.Should().Be("ERR001");
    }

    [Fact]
    public void AgentActivity_WithTag_ShouldAddTag()
    {
        var activity = new AgentActivity();

        activity.WithTag("key1", "value1")
               .WithTag("key2", "value2");

        activity.Tags.Should().ContainKey("key1");
        activity.Tags["key1"].Should().Be("value1");
        activity.Tags["key2"].Should().Be("value2");
    }

    [Fact]
    public void AgentActivity_WithMetric_ShouldAddMetric()
    {
        var activity = new AgentActivity();

        activity.WithMetric("duration_ms", 150.5)
               .WithMetric("tokens", 100);

        activity.Metrics.Should().ContainKey("duration_ms");
        activity.Metrics["duration_ms"].Should().Be(150.5);
        activity.Metrics["tokens"].Should().Be(100);
    }

    [Fact]
    public void AgentActivity_DurationMs_ShouldCalculateCorrectly()
    {
        var activity = new AgentActivity
        {
            StartTime = DateTimeOffset.UtcNow.AddMilliseconds(-500)
        };

        activity.Complete();

        activity.DurationMs.Should().BeGreaterOrEqualTo(500);
    }

    [Fact]
    public void AgentActivity_DurationMs_ShouldBeNullIfNotCompleted()
    {
        var activity = new AgentActivity();

        activity.DurationMs.Should().BeNull();
    }
}
