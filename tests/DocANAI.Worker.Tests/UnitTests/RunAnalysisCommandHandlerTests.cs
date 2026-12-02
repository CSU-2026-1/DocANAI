using CSharpFunctionalExtensions;
using DocANAI.Persistence.Entities;
using DocANAI.Persistence.Entities.Priorities;
using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.Entities.Users;
using DocANAI.Persistence.Repositories.AIModels;
using DocANAI.Persistence.Repositories.Answers;
using DocANAI.Persistence.Repositories.DocumentChunks;
using DocANAI.Persistence.Repositories.DocumentChunks.Models;
using DocANAI.Persistence.Repositories.ProcessingTasks;
using DocANAI.Persistence.Repositories.Questions;
using DocANAI.Persistence.ValueObjects;
using DocANAI.Worker.Features.RunAnalysis;
using DocANAI.Worker.Infrastructure.Chunking;
using DocANAI.Worker.Infrastructure.Llm;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DocANAI.Worker.Tests.UnitTests;

public class RunAnalysisCommandHandlerTests
{
    private const string NoInformationAnswer = "The document does not contain enough information.";

    private IProcessingTasksRepository _tasksRepository = null!;
    private IQuestionsRepository _questionsRepository = null!;
    private IAIModelsRepository _modelsRepository = null!;
    private IDocumentChunksRepository _chunksRepository = null!;
    private IAnswersRepository _answersRepository = null!;
    private IAnswerGenerator _answerGenerator = null!;
    private IEmbeddingClient _embeddingClient = null!;
    private ChunkSettings _chunkSettings = null!;
    private SearchSettings _searchSettings = null!;
    private IdOf<ProcessingTask> _taskId;

    [SetUp]
    public void SetUp()
    {
        _tasksRepository = Substitute.For<IProcessingTasksRepository>();
        _questionsRepository = Substitute.For<IQuestionsRepository>();
        _modelsRepository = Substitute.For<IAIModelsRepository>();
        _chunksRepository = Substitute.For<IDocumentChunksRepository>();
        _answersRepository = Substitute.For<IAnswersRepository>();
        _answerGenerator = Substitute.For<IAnswerGenerator>();
        _embeddingClient = Substitute.For<IEmbeddingClient>();
        _chunkSettings = new ChunkSettings();
        _searchSettings = new SearchSettings();

        var model = AIModel.Create(IdOf<AIModel>.New(), "gemma3", "4b");
        var task = ProcessingTask.Create(IdOf<ProcessingTask>.New(), IdOf<User>.New(), model.Id, IdOf<Priority>.New());
        _taskId = task.Id;

        _tasksRepository.GetByIdAsync(_taskId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Maybe<ProcessingTask>.From(task)));
        _modelsRepository.GetByIdAsync(model.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Maybe<AIModel>.From(model)));
        _answerGenerator.GenerateAnswerAsync(
                Arg.Any<string>(), Arg.Any<IReadOnlyList<RelevantChunk>>(), Arg.Any<Question>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("Test answer"));
    }

    [Test]
    public async Task each_question_is_searched_by_its_own_vector()
    {
        SetupQuestions(CreateQuestion(3), CreateQuestion(1), CreateQuestion(2));
        
        _chunksRepository.SearchAsync(_taskId, Arg.Any<float[]>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var vector = ci.Arg<float[]>();
                return Task.FromResult<IReadOnlyList<RelevantChunk>>(
                    [new RelevantChunk($"Fragment for question {vector[0]}", "doc.txt", 0, 0.9)]);
            });

        await CreateHandler().Handle(new RunAnalysisCommand(_taskId), CancellationToken.None);

        foreach (var number in new[] { 1, 2, 3 })
        {
            await _answerGenerator.Received(1).GenerateAnswerAsync(
                Arg.Any<string>(),
                Arg.Is<IReadOnlyList<RelevantChunk>>(chunks => chunks.Single().Content == $"Fragment for question {number}"),
                Arg.Is<Question>(q => q.QuestionNumber == number),
                Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task chunks_below_min_similarity_are_not_passed_to_generator()
    {
        _searchSettings.MinSimilarity = 0.7;
        SetupQuestions(CreateQuestion(1));
        SetupSearchResult(
            new RelevantChunk("Above threshold", "doc.txt", 0, 0.9),
            new RelevantChunk("On threshold", "doc.txt", 1, 0.7),
            new RelevantChunk("Below threshold", "doc.txt", 2, 0.5));

        await CreateHandler().Handle(new RunAnalysisCommand(_taskId), CancellationToken.None);

        await _answerGenerator.Received(1).GenerateAnswerAsync(
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<RelevantChunk>>(chunks =>
                chunks.Select(c => c.Content).SequenceEqual(new[] { "Above threshold", "On threshold" })),
            Arg.Any<Question>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task question_without_chunks_gets_no_information_answer_without_llm_call()
    {
        SetupQuestions(CreateQuestion(1));
        SetupSearchResult();

        await CreateHandler().Handle(new RunAnalysisCommand(_taskId), CancellationToken.None);

        await _answerGenerator.DidNotReceive().GenerateAnswerAsync(
            Arg.Any<string>(), Arg.Any<IReadOnlyList<RelevantChunk>>(), Arg.Any<Question>(), Arg.Any<CancellationToken>());
        await _answersRepository.Received(1).AddRangeAsync(
            Arg.Is<IEnumerable<Answer>>(answers => answers.Single().Text == NoInformationAnswer),
            Arg.Any<CancellationToken>());
    }

    private Question CreateQuestion(int number) =>
        Question.Create(IdOf<Question>.New(), _taskId, questionFileId: null, number, $"Question {number}");
    
    private void SetupQuestions(params Question[] questions)
    {
        _questionsRepository.GetByTaskIdAsync(_taskId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(questions.ToList()));

        var vectorsByText = questions.ToDictionary(
            q => _chunkSettings.QueryPrefix + q.Text,
            q => new[] { (float)q.QuestionNumber });

        _embeddingClient.EmbedAsync(Arg.Any<IReadOnlyList<string>>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult<IReadOnlyList<float[]>>(
                ci.Arg<IReadOnlyList<string>>().Select(text => vectorsByText[text]).ToList()));
    }

    private void SetupSearchResult(params RelevantChunk[] chunks) =>
        _chunksRepository.SearchAsync(_taskId, Arg.Any<float[]>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<RelevantChunk>>(chunks));

    private RunAnalysisCommandHandler CreateHandler() => new(
        _tasksRepository,
        _questionsRepository,
        _modelsRepository,
        _chunksRepository,
        _answersRepository,
        _answerGenerator,
        _embeddingClient,
        Options.Create(_chunkSettings),
        Options.Create(_searchSettings));
}
