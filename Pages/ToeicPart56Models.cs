using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

/// <summary>
/// Curated Part 5–6 phrase collection digitized from the "1000-cum-part-5-6-2027" handout.
/// Kept separate from <see cref="ToeicData"/> so the 2,300-word bank stays untouched and this file loads lazily.
/// </summary>
public class ToeicPart56Data
{
    [JsonPropertyName("source")] public string Source { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("wordGroups")] public List<ToeicPart56WordGroup> WordGroups { get; set; } = new();
    [JsonPropertyName("commonPhrases")] public List<ToeicPart56Phrase> CommonPhrases { get; set; } = new();
}

public class ToeicPart56WordGroup
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("base")] public string Base { get; set; } = "";
    [JsonPropertyName("pos")] public string Pos { get; set; } = "";
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = "";
    [JsonPropertyName("family")] public List<ToeicPart56WordForm> Family { get; set; } = new();
    [JsonPropertyName("collocations")] public List<ToeicPart56Collocation> Collocations { get; set; } = new();
    [JsonPropertyName("examples")] public List<ToeicPart56Example> Examples { get; set; } = new();
    [JsonPropertyName("note")] public string? Note { get; set; }
}

public class ToeicPart56WordForm
{
    [JsonPropertyName("form")] public string Form { get; set; } = "";
    [JsonPropertyName("pos")] public string Pos { get; set; } = "";
    [JsonPropertyName("meaning")] public string Meaning { get; set; } = "";
}

public class ToeicPart56Collocation
{
    [JsonPropertyName("en")] public string En { get; set; } = "";
    [JsonPropertyName("vi")] public string Vi { get; set; } = "";
    [JsonPropertyName("cloze")] public string? Cloze { get; set; }
    [JsonPropertyName("answer")] public string? Answer { get; set; }
}

public class ToeicPart56Example
{
    [JsonPropertyName("en")] public string En { get; set; } = "";
    [JsonPropertyName("vi")] public string Vi { get; set; } = "";
}

public class ToeicPart56Phrase
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("number")] public int Number { get; set; }
    [JsonPropertyName("en")] public string En { get; set; } = "";
    [JsonPropertyName("vi")] public string Vi { get; set; } = "";
    [JsonPropertyName("pattern")] public string? Pattern { get; set; }
    [JsonPropertyName("variants")] public List<string> Variants { get; set; } = new();
    [JsonPropertyName("synonyms")] public List<string> Synonyms { get; set; } = new();
    [JsonPropertyName("note")] public string? Note { get; set; }
    [JsonPropertyName("cloze")] public string? Cloze { get; set; }
    [JsonPropertyName("answer")] public string? Answer { get; set; }
}

/// <summary>Flattened study/review card used by the Part 5–6 UI (one card per word group or common phrase).</summary>
public sealed class ToeicPart56Card
{
    public string Id { get; set; } = "";
    public bool IsPhrase { get; set; }
    public string Front { get; set; } = "";
    public string Pos { get; set; } = "";
    public string Meaning { get; set; } = "";
    public List<ToeicPart56WordForm> Family { get; set; } = new();
    public List<ToeicPart56Collocation> Collocations { get; set; } = new();
    public List<ToeicPart56Example> Examples { get; set; } = new();
    public List<string> Variants { get; set; } = new();
    public List<string> Synonyms { get; set; } = new();
    public string? Note { get; set; }
    public string SearchBlob { get; set; } = "";
}
