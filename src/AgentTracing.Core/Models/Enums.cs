namespace AgentTracing.Core.Models;

/// <summary>
/// Represents the type of agent feature being used
/// </summary>
public enum FeatureType
{
    Agent,
    Copilot,
    Chat,
    Workflow
}

/// <summary>
/// Represents the type of activity being performed
/// </summary>
public enum ActivityType
{
    // Main Flow Activities
    AgentProcessStart,
    AgentProcessEnd,
    
    // Memory Operations
    MemoryRetrieve,
    MemoryStore,
    MemoryUpdate,
    MemoryDelete,
    MessagesRetrieved,
    MessageProcessing,
    
    // Query Processing
    QueryPreparation,
    QueryTransformation,
    QueryExecution,
    
    // Embedding Operations
    EmbeddingGeneration,
    EmbeddingRetrieval,
    
    // Knowledge Base Operations
    KnowledgeBaseQuery,
    DocumentRetrieval,
    DocumentIndexing,
    
    // LLM Operations
    LLMPromptPreparation,
    LLMGeneration,
    LLMStreamingStart,
    LLMStreamingEnd,
    
    // Tool Execution
    ToolThinking,
    ToolSelection,
    ToolCalling,
    ToolOutputCapture,
    ToolResponseProcessing,
    ToolIteration,
    ToolResult,
    
    // Response Handling
    ResponseGeneration,
    ResponseStreaming,
    ResponseComplete,
    
    // Error Handling
    ErrorOccurred,
    RetryAttempt,
    
    // Custom Activities
    Custom
}

/// <summary>
/// Represents the status of an activity
/// </summary>
public enum ActivityStatus
{
    Pending,
    InProgress,
    Success,
    Error,
    Cancelled,
    Timeout,
    Retrying
}

/// <summary>
/// Represents the log level of an activity
/// </summary>
public enum ActivityLevel
{
    Trace,
    Debug,
    Info,
    Warning,
    Error,
    Critical
}

/// <summary>
/// Represents the type of tool being executed
/// </summary>
public enum ToolType
{
    Function,
    Api,
    Database,
    FileSystem,
    WebSearch,
    CodeExecution,
    Custom
}

/// <summary>
/// Represents the type of LLM model
/// </summary>
public enum LLMModelType
{
    GPT4,
    GPT4Turbo,
    GPT35Turbo,
    Claude3Opus,
    Claude3Sonnet,
    Claude35Sonnet,
    Gemini,
    Llama,
    Mistral,
    Custom
}

/// <summary>
/// Represents the type of embedding model
/// </summary>
public enum EmbeddingModelType
{
    OpenAIAda,
    OpenAISmall,
    OpenAILarge,
    Cohere,
    HuggingFace,
    Custom
}
