using DocANAI.Persistence.Entities;

namespace DocANAI.Worker.Infrastructure.Llm.Extensions;

internal static class AIModelExtensions
{
    internal static string ToOllamaName(this AIModel model) => $"{model.Name}:{model.Version}";
}