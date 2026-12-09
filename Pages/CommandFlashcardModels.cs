using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

public class FlashcardData
{
    [JsonPropertyName("decks")] public List<FlashcardDeck> Decks { get; set; } = new();
}

public class FlashcardDeck
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("titleVi")] public string TitleVi { get; set; } = "";
    [JsonPropertyName("icon")] public string Icon { get; set; } = "";
    [JsonPropertyName("color")] public string Color { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("descriptionVi")] public string DescriptionVi { get; set; } = "";
    [JsonPropertyName("cards")] public List<Flashcard> Cards { get; set; } = new();
}

public class Flashcard
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("command")] public string Command { get; set; } = "";
    [JsonPropertyName("commandVi")] public string CommandVi { get; set; } = "";
    [JsonPropertyName("explanation")] public string Explanation { get; set; } = "";
    [JsonPropertyName("explanationVi")] public string ExplanationVi { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
}
