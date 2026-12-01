using DocANAI.Persistence.Repositories.AIModels;
using DocANAI.Worker.Infrastructure.Llm.Extensions;
using Microsoft.Extensions.Options;

namespace DocANAI.Worker.Infrastructure.Llm.Ollama;

internal sealed class OllamaModelLoader(
    IServiceScopeFactory scopeFactory, 
    IOptions<OllamaSettings> settings, 
    ILogger<OllamaModelLoader> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        logger.LogInformation("Ollama ModelLoader started");
        await using var scope = scopeFactory.CreateAsyncScope();
        var ollamaClient = scope.ServiceProvider.GetRequiredService<IOllamaClient>();
        var repository = scope.ServiceProvider.GetRequiredService<IAIModelsRepository>();
        var embeddingModel = settings.Value.EmbeddingModel;
        
        var availableModels = await repository.GetAvailableModelsAsync(ct).ConfigureAwait(false);
        
        var requiredModels = availableModels.Select(m => m.ToOllamaName()).ToList();
        
        if (!string.IsNullOrWhiteSpace(embeddingModel))
            requiredModels.Add(embeddingModel);

        var installedModels = await ollamaClient.GetAvailableModelsAsync(ct).ConfigureAwait(false);

        var modelsToInstall = requiredModels.Except(installedModels).ToList();

        foreach (var model in modelsToInstall)
        {
            logger.LogInformation("Pulling Ollama model {Model}", model);
            await ollamaClient.PullModelAsync(model, ct).ConfigureAwait(false);
        }
        
        logger.LogInformation("All required Ollama models are available");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}