using System.Text;
using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.Repositories.ProcessingTasks;
using DocANAI.Persistence.ValueObjects;
using DocANAI.Worker.Features.BuildReport;
using DocANAI.Worker.Features.IndexDocuments.GenerateEmbeddings;
using DocANAI.Worker.Features.IndexDocuments.SaveChunks;
using DocANAI.Worker.Features.IndexDocuments.SplitDocuments;
using DocANAI.Worker.Features.ParseDocuments;
using DocANAI.Worker.Features.RunAnalysis;
using MediatR;
using TaskStatusEnum = DocANAI.Persistence.Entities.ProcessingTasks.TaskStatus;


namespace DocANAI.Worker.Features.ProcessTask;

internal sealed class ProcessTaskCommandHandler(
    IMediator mediator,
    IProcessingTasksRepository repository,
    ILogger<ProcessTaskCommandHandler> logger)
    : IRequestHandler<ProcessTaskCommand>
{
    public async Task Handle(ProcessTaskCommand request, CancellationToken ct)
    {
        var taskId = request.TaskId;

        try
        {
            var maybeTask = await repository.GetByIdAsync(taskId, ct);
            if (maybeTask.HasNoValue) return;

            var task = maybeTask.Value;
            if (task.Status != TaskStatusEnum.Processing) return;

            logger.LogInformation("Task {TaskId}: Starting document parsing...", (Guid)taskId);
            var documents = await mediator.Send(new ExtractTextFromDocumentsQuery(taskId), ct);

            logger.LogInformation("Task {TaskId}: Splitting documents into chunks...", (Guid)taskId);
            var chunks = await mediator.Send(new SplitDocumentsIntoChunksQuery(documents), ct);
            
            logger.LogInformation("Task {TaskId}: Generating embeddings...", (Guid)taskId);
            var embeddings = await mediator.Send(new GenerateChunkEmbeddingsQuery(chunks), ct);
            
            logger.LogInformation("Task {TaskId}: Saving chunks...", (Guid)taskId);
            await mediator.Send(new SaveDocumentChunksCommand(taskId, chunks, embeddings), ct);
            
            var documentText = BuildAnalysisText(documents);
            
            logger.LogInformation("Task {TaskId}: Starting LLM analysis...", (Guid)taskId);
            await mediator.Send(new RunAnalysisCommand(taskId, documentText), ct);

            logger.LogInformation("Task {TaskId}: Generating report...", (Guid)taskId);
            await mediator.Send(new BuildExcelReportCommand(taskId), ct);

            task.Complete();
            await repository.UpdateAsync(task, ct);
            logger.LogInformation("Task {TaskId} completed successfully.", (Guid)taskId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Processing failed for task {TaskId}", (Guid)taskId);
            await FailTaskAsync(taskId, ct);
            throw;
        }
    }

    private async Task FailTaskAsync(IdOf<ProcessingTask> taskId, CancellationToken ct)
    {
        var maybeTask = await repository.GetByIdAsync(taskId, ct);
        if (maybeTask.HasNoValue) return;

        var task = maybeTask.Value;
        if (task.Status is TaskStatusEnum.Done or TaskStatusEnum.Failed) return;

        task.Fail();
        await repository.UpdateAsync(task, ct);
    }
    
    private static string BuildAnalysisText(IReadOnlyList<ExtractedDocument> documents)
    {
        var builder = new StringBuilder();

        foreach (var document in documents)
        {
            builder.AppendLine($"--- Document: {document.Filename} ---");
            builder.AppendLine(document.Text);
            builder.AppendLine();
        }

        return builder.ToString().Trim();
    }
}