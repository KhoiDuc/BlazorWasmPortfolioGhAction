using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

/// <summary>
/// 100 IELTS Speaking idioms digitized from the "100-idiom-ielts-speaking" handout.
/// Loaded lazily by the Speaking Studio idioms tab and kept separate from speaking.json.
/// </summary>
public class SpeakingIdiomData
{
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("items")] public List<SpeakingIdiomItem> Items { get; set; } = new();
}

public class SpeakingIdiomItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("idiom")] public string Idiom { get; set; } = "";
    /// <summary>Vietnamese meaning (vi file) or concise English definition (en file).</summary>
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = "";
    [JsonPropertyName("example")] public string Example { get; set; } = "";
    /// <summary>The exact (or inflected) idiom segment highlighted in <see cref="Example"/>.</summary>
    [JsonPropertyName("highlight")] public string Highlight { get; set; } = "";
}
