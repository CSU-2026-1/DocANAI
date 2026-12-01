namespace DocANAI.Worker.Infrastructure.Llm.Ollama.Models;


internal sealed class OllamaGetAvailableModelsResponse
{
    public OllamaModelInfo[] Models { get; init; } = [];
}

internal sealed class OllamaModelInfo
{
    public string Name { get; init; } = null!;
}