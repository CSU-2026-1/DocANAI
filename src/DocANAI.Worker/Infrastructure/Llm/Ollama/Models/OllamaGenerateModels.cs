namespace DocANAI.Worker.Infrastructure.Llm.Ollama.Models;

internal sealed class OllamaGenerateRequest
{
    public string Model { get; init; } = null!;
    
    public string Prompt { get; init; } = null!;
    
    public bool Stream { get; init; }

    public OllamaGenerateQueryOptions Options { get; init; } = null!;
}

internal sealed class OllamaGenerateResponse
{
    public string? Response { get; init; }
}

internal sealed class OllamaGenerateQueryOptions
{
    public int NumCtx { get; init; }
}