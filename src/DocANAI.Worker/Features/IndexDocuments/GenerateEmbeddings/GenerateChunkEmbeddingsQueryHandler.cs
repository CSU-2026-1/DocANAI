using DocANAI.Worker.Infrastructure.Chunking;
using DocANAI.Worker.Infrastructure.Llm;
using MediatR;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Features.IndexDocuments.GenerateEmbeddings;

internal sealed class GenerateChunkEmbeddingsQueryHandler(
    IEmbeddingClient embeddingClient,
    IOptions<ChunkSettings> chunkSettings
    ) : IRequestHandler<GenerateChunkEmbeddingsQuery, IReadOnlyList<float[]>>
{
    public async Task<IReadOnlyList<float[]>> Handle(GenerateChunkEmbeddingsQuery request, CancellationToken ct)
    {
        var texts = request.TextChunks.Select(c => chunkSettings.Value.PassagePrefix + c.Text).ToList();
        return await embeddingClient.EmbedAsync(texts, ct);
    }
}