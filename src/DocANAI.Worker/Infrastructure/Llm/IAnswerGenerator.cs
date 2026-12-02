using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.DocumentChunks.Models;

namespace DocANAI.Worker.Infrastructure.Llm;

public interface IAnswerGenerator
{
    Task<string> GenerateAnswerAsync(
        string modelName,
        IReadOnlyList<RelevantChunk> chunks,
        Question question,
        CancellationToken ct = default);
}
