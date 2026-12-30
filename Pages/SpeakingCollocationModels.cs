using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

/// <summary>
/// "1000 Collocations ăn điểm trong IELTS Writing" (20 topics, 1000 collocations).
/// Loaded lazily by the Speaking Studio collocations tab and kept separate from speaking.json.
/// </summary>
public class SpeakingCollocationData
{
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("topics")] public List<SpeakingCollocationTopic> Topics { get; set; } = new();
    [JsonPropertyName("items")] public List<SpeakingCollocationItem> Items { get; set; } = new();
}

public class SpeakingCollocationTopic
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("count")] public int Count { get; set; }
}

public class SpeakingCollocationItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("topicId")] public string TopicId { get; set; } = "";
    [JsonPropertyName("topicNumber")] public int TopicNumber { get; set; }
    /// <summary>Localized topic name (Vietnamese in vi file, English in en file).</summary>
    [JsonPropertyName("topic")] public string Topic { get; set; } = "";
    [JsonPropertyName("level")] public string Level { get; set; } = "";
    [JsonPropertyName("collocation")] public string Collocation { get; set; } = "";
    /// <summary>Vietnamese meaning (vi file) or concise English gloss (en file).</summary>
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = "";
}
