namespace DocANAI.Persistence.Repositories.DocumentChunks.Models;

public sealed record RelevantChunk(
    string Content, 
    string Filename,
    int ChunkIndex,
    double Similarity
);