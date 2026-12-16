using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Shared.Model
{
    public class ContentHolder
    {
        [JsonPropertyName("page")]
        public string? Page { get; set; }

        [JsonPropertyName("section")]
        public string? Section { get; set; }

        [JsonPropertyName("subSection")]
        public string? SubSection { get; set; }

        [JsonPropertyName("content")]
        public string? Content { get; set; }

        [JsonPropertyName("id")]
        public int Id { get; set; }

        // Backwards compatibility getters/setters for legacy code
        [JsonIgnore]
        public string? page { get => Page; set => Page = value; }

        [JsonIgnore]
        public string? section { get => Section; set => Section = value; }

        [JsonIgnore]
        public string? subSection { get => SubSection; set => SubSection = value; }

        [JsonIgnore]
        public string? content { get => Content; set => Content = value; }

        [JsonIgnore]
        public int id { get => Id; set => Id = value; }
    }
}
