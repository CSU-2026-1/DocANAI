using MediatR;

namespace DocANAI.Worker.Features.IndexDocuments.GenerateEmbeddings;

public sealed record GenerateChunkEmbeddingsQuery(IReadOnlyList<DocumentTextChunk> TextChunks)
    : IRequest<IReadOnlyList<float[]>>;