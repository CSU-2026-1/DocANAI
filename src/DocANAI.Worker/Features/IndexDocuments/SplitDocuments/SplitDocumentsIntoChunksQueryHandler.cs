using DocANAI.Worker.Infrastructure.Chunking;
using MediatR;

namespace DocANAI.Worker.Features.IndexDocuments.SplitDocuments;

internal sealed class SplitDocumentsIntoChunksQueryHandler(
    IDocumentChunker chunker) : IRequestHandler<SplitDocumentsIntoChunksQuery, IReadOnlyList<DocumentTextChunk>>
{
    public Task<IReadOnlyList<DocumentTextChunk>> Handle(SplitDocumentsIntoChunksQuery request, CancellationToken ct)
    {
        var chunks = new List<DocumentTextChunk>();

        foreach (var document in request.Documents)
        {
            foreach (var textChunk in chunker.Split(document.Text))
            {
                chunks.Add(new DocumentTextChunk(
                    document.SourceDocumentId,
                    textChunk.Index,
                    textChunk.Text
                ));
            }
        }
        return Task.FromResult<IReadOnlyList<DocumentTextChunk>>(chunks);
    }
}