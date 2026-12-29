using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

/// <summary>
/// Paraphrasing pairs for TOEIC Listening Part 3–4, digitized from the
/// "paraphrasing-part-3-4" handout. Loaded lazily and kept separate from <see cref="ToeicData"/>.
/// </summary>
public class ToeicPart34Data
{
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("items")] public List<ToeicPart34Item> Items { get; set; } = new();
}

public class ToeicPart34Item
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("original")] public string Original { get; set; } = "";
    [JsonPropertyName("paraphrase")] public string Paraphrase { get; set; } = "";
    /// <summary>Vietnamese meaning (vi file) or concise English gloss (en file).</summary>
    [JsonPropertyName("vi")] public string Vi { get; set; } = "";
}
