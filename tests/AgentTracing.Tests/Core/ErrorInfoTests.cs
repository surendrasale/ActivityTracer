using AgentTracing.Core.Models;
using FluentAssertions;
using Xunit;

namespace AgentTracing.Tests.Core;

public class ErrorInfoTests
{
    [Fact]
    public void ErrorInfo_FromException_ShouldCaptureBasicInfo()
    {
        var exception = new InvalidOperationException("Test error message");

        var errorInfo = ErrorInfo.FromException(exception);

        errorInfo.Message.Should().Be("Test error message");
        errorInfo.Code.Should().Be("InvalidOperationException");
        errorInfo.ExceptionType.Should().Contain("InvalidOperationException");
    }

    [Fact]
    public void ErrorInfo_FromException_ShouldCaptureStackTrace()
    {
        Exception? exception = null;
        try
        {
            throw new InvalidOperationException("Test error");
        }
        catch (Exception ex)
        {
            exception = ex;
        }

        var errorInfo = ErrorInfo.FromException(exception!);

        errorInfo.StackTrace.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void ErrorInfo_FromException_ShouldCaptureInnerException()
    {
        var innerException = new ArgumentException("Inner error");
        var exception = new InvalidOperationException("Outer error", innerException);

        var errorInfo = ErrorInfo.FromException(exception);

        errorInfo.InnerError.Should().NotBeNull();
        errorInfo.InnerError!.Message.Should().Be("Inner error");
        errorInfo.InnerError.Code.Should().Be("ArgumentException");
    }

    [Fact]
    public void ErrorInfo_FromException_WithoutStackTrace_ShouldOmitStackTrace()
    {
        Exception? exception = null;
        try
        {
            throw new InvalidOperationException("Test error");
        }
        catch (Exception ex)
        {
            exception = ex;
        }

        var errorInfo = ErrorInfo.FromException(exception!, includeStackTrace: false);

        errorInfo.StackTrace.Should().BeNull();
    }

    [Fact]
    public void ErrorInfo_Sanitize_ShouldRemoveStackTrace()
    {
        var errorInfo = new ErrorInfo
        {
            Code = "ERR001",
            Message = "Error message",
            StackTrace = "at Test.Method() in file.cs:line 10",
            Details = new Dictionary<string, string> { ["key"] = "value" }
        };

        var sanitized = errorInfo.Sanitize();

        sanitized.StackTrace.Should().BeNull();
        sanitized.Details.Should().BeEmpty();
        sanitized.Code.Should().Be("ERR001");
        sanitized.Message.Should().Be("Error message");
    }

    [Fact]
    public void ErrorInfo_Sanitize_ShouldSanitizeInnerError()
    {
        var errorInfo = new ErrorInfo
        {
            Message = "Outer error",
            StackTrace = "outer stack",
            InnerError = new ErrorInfo
            {
                Message = "Inner error",
                StackTrace = "inner stack"
            }
        };

        var sanitized = errorInfo.Sanitize();

        sanitized.InnerError.Should().NotBeNull();
        sanitized.InnerError!.StackTrace.Should().BeNull();
    }

    [Fact]
    public void ErrorInfo_FromException_ShouldCaptureExceptionData()
    {
        var exception = new InvalidOperationException("Test error");
        exception.Data["CustomKey"] = "CustomValue";

        var errorInfo = ErrorInfo.FromException(exception);

        errorInfo.Details.Should().ContainKey("CustomKey");
        errorInfo.Details["CustomKey"].Should().Be("CustomValue");
    }
}
