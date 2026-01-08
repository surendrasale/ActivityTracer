namespace AgentTracing.Core.Models;

/// <summary>
/// Represents error information for failed activities
/// </summary>
public class ErrorInfo
{
    /// <summary>
    /// Error code for categorization
    /// </summary>
    public string? Code { get; set; }

    /// <summary>
    /// Error message
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Exception type name
    /// </summary>
    public string? ExceptionType { get; set; }

    /// <summary>
    /// Stack trace (should be sanitized for production)
    /// </summary>
    public string? StackTrace { get; set; }

    /// <summary>
    /// Inner error if nested
    /// </summary>
    public ErrorInfo? InnerError { get; set; }

    /// <summary>
    /// Additional error details
    /// </summary>
    public Dictionary<string, string> Details { get; set; } = new();

    /// <summary>
    /// Creates ErrorInfo from an exception
    /// </summary>
    public static ErrorInfo FromException(Exception ex, bool includeStackTrace = true)
    {
        var error = new ErrorInfo
        {
            Code = ex.GetType().Name,
            Message = ex.Message,
            ExceptionType = ex.GetType().FullName,
            StackTrace = includeStackTrace ? ex.StackTrace : null
        };

        if (ex.InnerException != null)
        {
            error.InnerError = FromException(ex.InnerException, includeStackTrace);
        }

        // Add common exception properties
        if (ex.Data.Count > 0)
        {
            foreach (var key in ex.Data.Keys)
            {
                if (key != null)
                {
                    error.Details[key.ToString()!] = ex.Data[key]?.ToString() ?? string.Empty;
                }
            }
        }

        return error;
    }

    /// <summary>
    /// Creates a sanitized version for production logging
    /// </summary>
    public ErrorInfo Sanitize()
    {
        return new ErrorInfo
        {
            Code = Code,
            Message = Message,
            ExceptionType = ExceptionType,
            StackTrace = null, // Remove stack trace
            InnerError = InnerError?.Sanitize(),
            Details = new Dictionary<string, string>() // Remove potentially sensitive details
        };
    }
}
