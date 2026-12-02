using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.Repositories.DocumentChunks.Models;
using DocANAI.Persistence.ValueObjects;

namespace DocANAI.Persistence.Repositories.DocumentChunks;

public interface IDocumentChunksRepository
{
    Task ReplaceByTaskIdAsync(IdOf<ProcessingTask> taskId, IReadOnlyCollection<DocumentChunk> chunks, CancellationToken ct = default);

    Task<IReadOnlyList<RelevantChunk>> SearchAsync(IdOf<ProcessingTask> taskId, float[] queryEmbedding, int topK,
        CancellationToken ct = default);
}