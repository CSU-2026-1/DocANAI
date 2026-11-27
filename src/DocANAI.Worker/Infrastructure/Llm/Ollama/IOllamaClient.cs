namespace DocANAI.Worker.Infrastructure.Llm.Ollama;

public interface IOllamaClient
{
    Task<string> GenerateAsync(string model, string prompt, CancellationToken ct = default);
    Task<List<string>> GetAvailableModelsAsync(CancellationToken ct = default);
    Task PullModelAsync(string model, CancellationToken ct = default);
}
