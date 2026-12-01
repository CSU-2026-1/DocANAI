using DocANAI.Worker.Features.ParseDocuments;
using MediatR;

namespace DocANAI.Worker.Features.IndexDocuments.SplitDocuments;

public sealed record SplitDocumentsIntoChunksQuery(
    IReadOnlyList<ExtractedDocument> Documents)
    : IRequest<IReadOnlyList<DocumentTextChunk>>;