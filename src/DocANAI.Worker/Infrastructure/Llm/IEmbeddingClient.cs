namespace DocANAI.Worker.Infrastructure.Llm;

public interface IEmbeddingClient
{ 
    Task<IReadOnlyList<float[]>> EmbedAsync(IReadOnlyList<string> texts, CancellationToken ct = default);
}