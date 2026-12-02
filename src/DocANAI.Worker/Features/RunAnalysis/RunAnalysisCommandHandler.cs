using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.AIModels;
using DocANAI.Persistence.Repositories.Answers;
using DocANAI.Persistence.Repositories.DocumentChunks;
using DocANAI.Persistence.Repositories.ProcessingTasks;
using DocANAI.Persistence.Repositories.Questions;
using DocANAI.Persistence.ValueObjects;
using DocANAI.Worker.Infrastructure.Chunking;
using DocANAI.Worker.Infrastructure.Llm;
using DocANAI.Worker.Infrastructure.Llm.Extensions;
using MediatR;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Features.RunAnalysis;

public class RunAnalysisCommandHandler(
    IProcessingTasksRepository processingTasksRepository,
    IQuestionsRepository questionsRepository,
    IAIModelsRepository aiModelsRepository,
    IDocumentChunksRepository documentChunksRepository,
    IAnswersRepository answersRepository,
    IAnswerGenerator answerGenerator,
    IEmbeddingClient embeddingClient,
    IOptions<ChunkSettings> chunkSettings,
    IOptions<SearchSettings> searchSettings
    )
    : IRequestHandler<RunAnalysisCommand>
{
    public async Task Handle(RunAnalysisCommand request, CancellationToken ct)
    {
        var maybeTask = await processingTasksRepository.GetByIdAsync(request.TaskId, ct);
        if (maybeTask.HasNoValue) throw new InvalidOperationException("Task not found");
        var task = maybeTask.Value;

        var maybeModel = await aiModelsRepository.GetByIdAsync(task.ModelId, ct);
        if (maybeModel.HasNoValue) throw new InvalidOperationException("Model not found");
        var modelName = maybeModel.Value.ToOllamaName();

        var questions = await questionsRepository.GetByTaskIdAsync(request.TaskId, ct);
        if (questions.Count == 0) throw new InvalidOperationException("No questions found");

        var answers = new List<Answer>(questions.Count);
        var orderedQuestions = questions.OrderBy(q => q.QuestionNumber).ToList();
        
        var texts = orderedQuestions.Select(q => chunkSettings.Value.QueryPrefix + q.Text).ToList();
        var questionVectors = await embeddingClient.EmbedAsync(texts, ct);
        
        var minSimilarity = searchSettings.Value.MinSimilarity;
        
        for (var i = 0; i < orderedQuestions.Count; i++)
        {
            var question = orderedQuestions[i];
            
            var chunks = await documentChunksRepository.SearchAsync(request.TaskId, questionVectors[i], searchSettings.Value.TopK, ct);

            if (minSimilarity is not null)
                chunks = chunks.Where(c => c.Similarity >= minSimilarity).ToList();
            
            string answerText;
            if (chunks.Count == 0)
            {
                answerText = "В документах нет информации для ответа на этот вопрос.";
            }
            else
            {
                // временно, до шага 8: склеить Content всех чанков в одну строку
                var context = string.Join("\n\n", chunks.Select(c => c.Content));
                answerText = await answerGenerator.GenerateAnswerAsync(modelName, context, question, ct);
            }

            answers.Add(Answer.Create(
                IdOf<Answer>.New(),
                question.Id,
                request.TaskId,
                answerText,
                modelAccuracy: 0m));
        }

        await answersRepository.AddRangeAsync(answers, ct);
    }
}