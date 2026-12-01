namespace DocANAI.Worker.Infrastructure.Llm.Ollama.Models;

internal sealed class OllamaPullModelRequest
{
    public string Model { get; init; } = null!;
    public bool Stream { get; init; } = false;
}

internal sealed class OllamaPullModelResponse
{
    public string? Status { get; init; }
}
