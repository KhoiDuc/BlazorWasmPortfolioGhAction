using System.IO;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Tests;

/// <summary>
/// Helpers for the split dev-learning data layout:
/// wwwroot/sample-data/dev-learning-index.json (metadata + article summaries)
/// wwwroot/sample-data/dev-learning/{seriesId}.json (full article sections/content).
/// </summary>
public static class DevLearningData
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static string FindDataPath(string relativePath) => ToeicJsonTest.FindDataPath(relativePath);

    public static DevBlogData LoadIndex()
    {
        var path = FindDataPath(Path.Combine("dev-learning-index.json"));
        if (!File.Exists(path))
            throw new FileNotFoundException($"dev-learning-index.json not found at {path}");

        var data = JsonSerializer.Deserialize<DevBlogData>(File.ReadAllText(path), Options);
        return data ?? throw new InvalidOperationException("dev-learning-index.json deserialized to null");
    }

    public static DevSeries LoadSeries(string seriesId)
    {
        var path = FindDataPath(Path.Combine("dev-learning", seriesId + ".json"));
        if (!File.Exists(path))
            throw new FileNotFoundException($"Series file not found at {path}");

        var series = JsonSerializer.Deserialize<DevSeries>(File.ReadAllText(path), Options);
        return series ?? throw new InvalidOperationException($"Series {seriesId} deserialized to null");
    }
}
