using DocANAI.Persistence.Entities;
using DocANAI.Persistence.ValueObjects;

namespace DocANAI.Worker.Features.IndexDocuments;

public sealed record DocumentTextChunk(IdOf<SourceDocument> SourceDocumentId, int Index, string Text);