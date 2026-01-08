using AgentTracing.Sample.Services;
using Microsoft.AspNetCore.Mvc;

namespace AgentTracing.Sample.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AgentController : ControllerBase
{
    private readonly IAgentService _agentService;
    private readonly ILogger<AgentController> _logger;

    public AgentController(IAgentService agentService, ILogger<AgentController> logger)
    {
        _agentService = agentService;
        _logger = logger;
    }

    /// <summary>
    /// Process a user message and get an agent response
    /// </summary>
    [HttpPost("chat")]
    [ProducesResponseType<AgentResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AgentResponse>> Chat(
        [FromBody] AgentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Message is required");
        }

        // Generate session ID if not provided
        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            request.SessionId = Guid.NewGuid().ToString();
        }

        _logger.LogInformation("Processing chat request for session {SessionId}", request.SessionId);

        var response = await _agentService.ProcessAsync(request, cancellationToken);
        return Ok(response);
    }

    /// <summary>
    /// Process a user message with streaming response
    /// </summary>
    [HttpPost("chat/stream")]
    public async Task StreamChat(
        [FromBody] AgentRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            Response.StatusCode = 400;
            await Response.WriteAsync("Message is required");
            return;
        }

        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            request.SessionId = Guid.NewGuid().ToString();
        }

        Response.ContentType = "text/event-stream";
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");

        await foreach (var chunk in _agentService.ProcessStreamingAsync(request, cancellationToken))
        {
            await Response.WriteAsync($"data: {chunk}\n\n");
            await Response.Body.FlushAsync(cancellationToken);
        }

        await Response.WriteAsync("data: [DONE]\n\n");
    }

    /// <summary>
    /// Simple query endpoint for testing
    /// </summary>
    [HttpPost("query")]
    [ProducesResponseType<AgentResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AgentResponse>> Query(
        [FromBody] QueryRequest request,
        CancellationToken cancellationToken)
    {
        var agentRequest = new AgentRequest
        {
            SessionId = Guid.NewGuid().ToString(),
            Message = request.Query,
            UseTools = request.UseTools,
            UseKnowledgeBase = request.UseKnowledgeBase
        };

        var response = await _agentService.ProcessAsync(agentRequest, cancellationToken);
        return Ok(response);
    }
}

public class QueryRequest
{
    public string Query { get; set; } = string.Empty;
    public bool UseTools { get; set; } = true;
    public bool UseKnowledgeBase { get; set; } = true;
}
