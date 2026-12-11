using System.Text.Json.Serialization;

namespace BlazorWasmPortfolioGhAction.Pages;

public static class ToeicAudioChannelId
{
    public const string Immersion = "immersion";
    public const string Modules = "modules";
    public const string Traps = "traps";
    public const string AdvancedVocab = "advanced_vocab";
    public const string Grammar = "grammar";
    public const string VocabTopics = "vocab_topics";
}

public static class ToeicAudioLanguageMode
{
    public const string EnOnly = "en_only";
    public const string EnVi = "en_vi";
    public const string ViEn = "vi_en";
}

public static class ToeicAudioListenStyle
{
    public const string WorkRadio = "work_radio";
    public const string Shadowing = "shadowing";
}

public sealed class ToeicAudioChannelInfo
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Icon { get; init; } = "bi-broadcast";
    public string Badge { get; init; } = "";
    public int ItemCount { get; init; }
}

public sealed class ToeicAudioSegment
{
    [JsonPropertyName("lang")] public string Lang { get; set; } = "en"; // "en" | "vi"
    [JsonPropertyName("text")] public string Text { get; set; } = "";
    [JsonPropertyName("phase")] public string Phase { get; set; } = "en"; // "en" | "vi" | "example" | "tip"
    [JsonPropertyName("display")] public string Display { get; set; } = "";
}

public sealed class ToeicAudioTrack
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("subtitle")] public string Subtitle { get; set; } = "";
    [JsonPropertyName("category")] public string Category { get; set; } = "";
    [JsonPropertyName("segments")] public List<ToeicAudioSegment> Segments { get; set; } = new();
}

public sealed class ToeicAudioSettings
{
    public string ChannelId { get; set; } = ToeicAudioChannelId.Immersion;
    public string LanguageMode { get; set; } = ToeicAudioLanguageMode.EnVi;
    public string ListenStyle { get; set; } = ToeicAudioListenStyle.WorkRadio;
    public string AccentMode { get; set; } = "rotate"; // "rotate" | "en-US" | "en-GB" | "en-AU" | "en-CA"
    public double Rate { get; set; } = 0.95;
    public int RepeatEn { get; set; } = 1;
    public int ShadowPauseMs { get; set; } = 1500;
    public bool LoopAll { get; set; } = true;
    public bool Shuffle { get; set; } = false;
    public string ModuleCategoryFilter { get; set; } = "All";
    public string VocabCategoryId { get; set; } = "all";
    public bool MustKnowOnly { get; set; } = false;
    public int SleepTimerMinutes { get; set; } = 0;
}

public sealed class ToeicAudioResumeState
{
    public string ChannelId { get; set; } = ToeicAudioChannelId.Immersion;
    public int TrackIndex { get; set; } = 0;
    public string TrackTitle { get; set; } = "";
    public string LanguageMode { get; set; } = ToeicAudioLanguageMode.EnVi;
    public string ListenStyle { get; set; } = ToeicAudioListenStyle.WorkRadio;
    public string AccentMode { get; set; } = "rotate";
    public double Rate { get; set; } = 0.95;
    public string VocabCategoryId { get; set; } = "all";
    public string ModuleCategoryFilter { get; set; } = "All";
}

public sealed class ToeicRadioVoiceStatus
{
    [JsonPropertyName("supported")] public bool Supported { get; set; }
    [JsonPropertyName("hasEn")] public bool HasEn { get; set; }
    [JsonPropertyName("hasVi")] public bool HasVi { get; set; }
    [JsonPropertyName("accents")] public List<string> Accents { get; set; } = new();
}
