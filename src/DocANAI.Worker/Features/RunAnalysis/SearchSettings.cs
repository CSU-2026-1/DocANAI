namespace DocANAI.Worker.Features.RunAnalysis;

public sealed class SearchSettings
{
    public const string SectionName = "Search";

    public int TopK { get; set; } = 5;
    
    public double? MinSimilarity { get; set; } = null;
}