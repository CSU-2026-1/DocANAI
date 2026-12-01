using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.ValueObjects;
using MediatR;

namespace DocANAI.Worker.Features.IndexDocuments.SaveChunks;

public sealed record SaveDocumentChunksCommand(
    IdOf<ProcessingTask> TaskId,
    IReadOnlyList<DocumentTextChunk> Chunks, 
    IReadOnlyList<float[]> Embeddings
    ) : IRequest;