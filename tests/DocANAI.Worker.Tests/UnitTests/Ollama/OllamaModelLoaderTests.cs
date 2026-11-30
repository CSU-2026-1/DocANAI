using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Repositories.AIModels;
using DocANAI.Persistence.ValueObjects;
using DocANAI.Worker.Infrastructure.Llm.Ollama;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DocANAI.Worker.Tests.UnitTests.Ollama;

public class OllamaModelLoaderTests
{
    private IAIModelsRepository _repository = null!;
    private IOllamaClient _ollamaClient = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = Substitute.For<IAIModelsRepository>();
        _ollamaClient = Substitute.For<IOllamaClient>();
    }

    [Test]
    public async Task loader_pulls_model_missing_in_ollama()
    {
        SetupDbModels(AIModel.Create(IdOf<AIModel>.New(), "gemma3", "4b"));
        SetupInstalledModels();

        await CreateLoader().StartAsync(CancellationToken.None);

        await _ollamaClient.Received(1).PullModelAsync("gemma3:4b", Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task loader_skips_model_already_installed()
    {
        SetupDbModels(AIModel.Create(IdOf<AIModel>.New(), "gemma3", "4b"));
        SetupInstalledModels("gemma3:4b");

        await CreateLoader().StartAsync(CancellationToken.None);

        await _ollamaClient.DidNotReceive().PullModelAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private void SetupDbModels(params AIModel[] models) =>
        _repository.GetAvailableModelsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(models.ToList()));

    private void SetupInstalledModels(params string[] names) =>
        _ollamaClient.GetAvailableModelsAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(names.ToList()));

    private OllamaModelLoader CreateLoader(string embeddingModel = "")
    {
        var provider = new ServiceCollection()
            .AddSingleton(_repository)
            .AddSingleton(_ollamaClient)
            .BuildServiceProvider();

        var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
        var settings = Options.Create(new OllamaSettings { EmbeddingModel = embeddingModel });

        return new OllamaModelLoader(scopeFactory, settings, NullLogger<OllamaModelLoader>.Instance);
    }
}