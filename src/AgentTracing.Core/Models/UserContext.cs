namespace AgentTracing.Core.Models;

/// <summary>
/// Represents user context information for tracing
/// </summary>
public class UserContext
{
    /// <summary>
    /// Unique user identifier
    /// </summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>
    /// Tenant identifier for multi-tenant applications
    /// </summary>
    public string? TenantId { get; set; }

    /// <summary>
    /// Organization identifier
    /// </summary>
    public string? OrganizationId { get; set; }

    /// <summary>
    /// User's display name (should be anonymized in logs if PII concerns)
    /// </summary>
    public string? DisplayName { get; set; }

    /// <summary>
    /// User's email (should be hashed/anonymized in logs if PII concerns)
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// User roles for authorization context
    /// </summary>
    public List<string> Roles { get; set; } = new();

    /// <summary>
    /// IP address (anonymized if needed)
    /// </summary>
    public string? IpAddress { get; set; }

    /// <summary>
    /// User agent string
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Geographic region for data residency compliance
    /// </summary>
    public string? Region { get; set; }

    /// <summary>
    /// Additional user properties
    /// </summary>
    public Dictionary<string, string> Properties { get; set; } = new();

    /// <summary>
    /// Creates an anonymized version of the user context for logging
    /// </summary>
    public UserContext Anonymize()
    {
        return new UserContext
        {
            UserId = HashString(UserId),
            TenantId = TenantId,
            OrganizationId = OrganizationId,
            DisplayName = null, // Remove PII
            Email = Email != null ? HashString(Email) : null,
            Roles = Roles,
            IpAddress = AnonymizeIp(IpAddress),
            UserAgent = UserAgent,
            Region = Region,
            Properties = Properties
        };
    }

    private static string HashString(string input)
    {
        using var sha256 = System.Security.Cryptography.SHA256.Create();
        var bytes = System.Text.Encoding.UTF8.GetBytes(input);
        var hash = sha256.ComputeHash(bytes);
        return Convert.ToBase64String(hash)[..16]; // First 16 chars for brevity
    }

    private static string? AnonymizeIp(string? ip)
    {
        if (string.IsNullOrEmpty(ip)) return null;
        
        // For IPv4, mask last octet
        var parts = ip.Split('.');
        if (parts.Length == 4)
        {
            return $"{parts[0]}.{parts[1]}.{parts[2]}.xxx";
        }
        
        // For IPv6, mask last segments
        return ip.Contains(':') ? ip[..ip.LastIndexOf(':')] + ":xxxx" : ip;
    }
}

/// <summary>
/// Represents session context information
/// </summary>
public class SessionContext
{
    /// <summary>
    /// Unique session identifier
    /// </summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>
    /// Conversation identifier within the session
    /// </summary>
    public string? ConversationId { get; set; }

    /// <summary>
    /// When the session started
    /// </summary>
    public DateTimeOffset SessionStartTime { get; set; }

    /// <summary>
    /// Number of turns in the current conversation
    /// </summary>
    public int TurnCount { get; set; }

    /// <summary>
    /// Whether this is a new session
    /// </summary>
    public bool IsNewSession { get; set; }

    /// <summary>
    /// Session timeout duration
    /// </summary>
    public TimeSpan? SessionTimeout { get; set; }

    /// <summary>
    /// Additional session properties
    /// </summary>
    public Dictionary<string, object> Properties { get; set; } = new();
}
