using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Shared.Model
{
    public class RandomFact
    {
        [JsonPropertyName("id")]
        public string id { get; set; } = string.Empty;

        [JsonPropertyName("text")]
        public string text { get; set; } = string.Empty;

        [JsonPropertyName("source")]
        public string source { get; set; } = string.Empty;

        [JsonPropertyName("source_url")]
        public string sourceUrl { get; set; } = string.Empty;

        [JsonPropertyName("language")]
        public string language { get; set; } = string.Empty;

        [JsonPropertyName("permalink")]
        public string permaLink { get; set; } = string.Empty;
    }
}
