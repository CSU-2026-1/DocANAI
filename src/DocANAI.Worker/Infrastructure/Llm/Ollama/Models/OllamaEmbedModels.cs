namespace DocANAI.Worker.Infrastructure.Llm.Ollama.Models;

internal sealed class OllamaEmbedRequest
{
    public string Model { get; init; } = null!;
    
    public List<string> Input { get; init; } = null!;
    
    public bool Truncate { get; init; }
}

internal sealed class OllamaEmbedResponse
{
    public List<float[]> Embeddings { get; init; } = [];
}

