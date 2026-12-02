using DocANAI.Persistence.Entities.ProcessingTasks;
using DocANAI.Persistence.ValueObjects;
using MediatR;

namespace DocANAI.Worker.Features.RunAnalysis;

public sealed record RunAnalysisCommand(IdOf<ProcessingTask> TaskId, )
    : IRequest; 