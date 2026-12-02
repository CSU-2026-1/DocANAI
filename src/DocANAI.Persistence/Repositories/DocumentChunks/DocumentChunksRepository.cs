using DocANAI.Persistence.Abstractions;
using DocANAI.Persistence.Attributes;
using DocANAI.Persistence.Context;
using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.Repositories.DocumentChunks.Models;
using DocANAI.Persistence.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace DocANAI.Persistence.Repositories.DocumentChunks;

[Repository]
public class DocumentChunksRepository(PostgreSqlDbContext dbContext)
    : BaseRepository<DocumentChunk, IdOf<DocumentChunk>>(dbContext), IDocumentChunksRepository
{
    public Task DeleteByTaskIdAsync(IdOf<ProcessingTask> taskId, CancellationToken ct = default)
        => DbContext.DocumentChunks
            .Where(c => DbContext.SourceDocuments
                .Any(d => d.Id == c.SourceDocumentId && d.TaskId == taskId))
            .ExecuteDeleteAsync(ct);

    public async Task ReplaceByTaskIdAsync(IdOf<ProcessingTask> taskId, IReadOnlyCollection<DocumentChunk> chunks,
        CancellationToken ct = default)
    {
        await using var transaction = await DbContext.Database.BeginTransactionAsync(ct);

        await DeleteByTaskIdAsync(taskId, ct);
        await AddRangeAsync(chunks, ct);
        
        await transaction.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<RelevantChunk>> SearchAsync(IdOf<ProcessingTask> taskId, float[] queryEmbedding, int topK, CancellationToken ct = default)
    {
        var vector = new Vector(queryEmbedding);

        var documentsWithChunks = DbContext.DocumentChunks.Join(
            DbContext.SourceDocuments,
            c => c.SourceDocumentId,
            d => d.Id,
            (c, d)
                => new { Chunk = c, Document = d });

        var relevantChunks = await documentsWithChunks
            .Where(x => x.Document.TaskId == taskId &&  x.Chunk.Embedding != null)
            .OrderBy(x => x.Chunk.Embedding!.CosineDistance(vector))
            .Take(topK)
            .Select(x => new RelevantChunk(
                Content: x.Chunk.Content, 
                Filename: x.Document.Filename, 
                ChunkIndex: x.Chunk.ChunkIndex, 
                Similarity: 1 - x.Chunk.Embedding!.CosineDistance(vector)))
            .ToListAsync(ct);

        return relevantChunks;
    }
}