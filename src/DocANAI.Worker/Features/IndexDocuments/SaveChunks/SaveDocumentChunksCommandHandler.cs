using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.DocumentChunks;
using DocANAI.Persistence.ValueObjects;
using MediatR;
using Pgvector;

namespace DocANAI.Worker.Features.IndexDocuments.SaveChunks;

internal sealed class SaveDocumentChunksCommandHandler(
    IDocumentChunksRepository repository
    ) : IRequestHandler<SaveDocumentChunksCommand>
{
    public async Task Handle(SaveDocumentChunksCommand request, CancellationToken ct)
    {
        var chunks = request.Chunks;
        var embeddings = request.Embeddings;
        if (chunks.Count != embeddings.Count) throw new InvalidOperationException($"Chunks count {chunks.Count} does not match embeddings count {embeddings.Count}");

        var documentChunks = chunks
            .Zip(embeddings)
            .Select(pair => DocumentChunk.Create(
                IdOf<DocumentChunk>.New(),
                pair.First.SourceDocumentId,
                pair.First.Index,
                pair.First.Text,
                pageNumber: null,
                embedding: new Vector(pair.Second)))
            .ToList();
        
        await repository.ReplaceByTaskIdAsync(request.TaskId, documentChunks, ct);
    }
}