using System.Text;
using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.DocumentChunks.Models;
using DocANAI.Worker.Infrastructure.Llm.Ollama;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Infrastructure.Llm;

public sealed class AnswerGenerator(IOllamaClient ollamaClient) : IAnswerGenerator
{
    public Task<string> GenerateAnswerAsync(
        string modelName,
        IReadOnlyList<RelevantChunk> chunks,
        Question question,
        CancellationToken ct = default)
    {
        var prompt = BuildPrompt(chunks, question);
        return ollamaClient.GenerateAsync(modelName, prompt, ct);
    }
    
    private static string BuildFragmentsBlock(IReadOnlyList<RelevantChunk> chunks) =>
        string.Join("\n\n", chunks.Select((chunk, index) =>
            $"[Fragment {index + 1}] File: {chunk.Filename}\n{chunk.Content}"));
    
    private static string BuildPrompt(IReadOnlyList<RelevantChunk> chunks, Question question)
    {
        var builder = new StringBuilder();
        builder.AppendLine("You are a document analysis assistant.");
        builder.AppendLine("Answer ONLY using the fragments below.");
        builder.AppendLine("If the answer is not present in the fragments, reply exactly:");
        builder.AppendLine("\"The document does not contain enough information.\"");
        builder.AppendLine();
        builder.AppendLine("DOCUMENT FRAGMENTS:");
        builder.AppendLine(BuildFragmentsBlock(chunks));
        builder.AppendLine();
        builder.AppendLine($"QUESTION #{question.QuestionNumber}:");
        builder.AppendLine(question.Text);
        builder.AppendLine();
        builder.AppendLine("ANSWER:");
        return builder.ToString();
    }
}
