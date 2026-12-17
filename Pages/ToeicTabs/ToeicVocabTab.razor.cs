using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.ToeicTabs;

public partial class ToeicVocabTab : IAsyncDisposable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private IDailyVocabService DailyVocabService { get; set; } = default!;
    [Inject] private IBrokerAuthService BrokerAuth { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter] public ToeicData Data { get; set; } = default!;
    [Parameter] public EventCallback<string> OnSpeak { get; set; }

    private string _vocabMode = "daily";
    private string _selectedCatId = "cat-business";
    private string _selectedFlashcardCategory = "all";
    private string _gameCategoryId = "";
    private string _vocabSearchTerm = "";
    private bool _searchAcrossAllCategories = true;

    private List<ToeicWordItem> _currentDeck = new();
    private int _currentCardIndex = 0;
    private bool _isFlipped = false;
    private HashSet<string> _learnedWords = new();

    private int UnlearnedCount => Math.Max(0, AllWords.Count - _learnedWords.Count);

    private void ClearVocabSearch() => _vocabSearchTerm = "";

    private IEnumerable<ToeicWordItem> FilteredVocabList
    {
        get
        {
            var currentCat = Data.VocabCategories.FirstOrDefault(c => c.Id == _selectedCatId) ?? Data.VocabCategories.First();
            var baseList = _searchAcrossAllCategories || string.IsNullOrWhiteSpace(_vocabSearchTerm)
                ? (string.IsNullOrWhiteSpace(_vocabSearchTerm) ? currentCat.Items : AllWords)
                : currentCat.Items;

            if (string.IsNullOrWhiteSpace(_vocabSearchTerm)) return baseList;

            var term = _vocabSearchTerm.Trim().ToLowerInvariant();
            return baseList.Where(w =>
                w.En.ToLowerInvariant().Contains(term) ||
                w.Vi.ToLowerInvariant().Contains(term) ||
                (w.Collocation != null && w.Collocation.ToLowerInvariant().Contains(term)) ||
                (w.Pos != null && w.Pos.ToLowerInvariant().Contains(term)) ||
                (w.Example != null && w.Example.ToLowerInvariant().Contains(term)) ||
                (w.WordFamily != null && (
                    (w.WordFamily.V != null && w.WordFamily.V.ToLowerInvariant().Contains(term)) ||
                    (w.WordFamily.N != null && w.WordFamily.N.ToLowerInvariant().Contains(term)) ||
                    (w.WordFamily.Adj != null && w.WordFamily.Adj.ToLowerInvariant().Contains(term)) ||
                    (w.WordFamily.Adv != null && w.WordFamily.Adv.ToLowerInvariant().Contains(term))
                ))
            );
        }
    }

    // Daily vocab state
    private DailyVocabResult? _dailyResult;
    private bool _dailyLoading;
    private int _dailyCardIndex;
    private bool _isDailyFlipped;
    private bool _dailyGameStarted;
    private int _dailyStreak;
    private bool _isLoggedIn;

    private ToeicWordItem? _dailyCurrent => _dailyResult != null && _dailyResult.Words.Count > _dailyCardIndex
        ? _dailyResult.Words[_dailyCardIndex]
        : null;

    private string LoginHref => "/admin";

    private List<ToeicWordItem> AllWords => Data.VocabCategories.SelectMany(c => c.Items).ToList();

    private ToeicVocabCategory GameTopicOfTheDay
    {
        get
        {
            var dayOfYear = DateTime.UtcNow.DayOfYear;
            var idx = (dayOfYear - 1) % Data.VocabCategories.Count;
            return Data.VocabCategories[idx];
        }
    }

    private ToeicWordItem? CurrentWord => _currentDeck.Count > _currentCardIndex ? _currentDeck[_currentCardIndex] : null;

    private int LearnedCount => _currentDeck.Count(w => _learnedWords.Contains(w.En));

    private double ProgressPercentage => _currentDeck.Any() ? Math.Round((double)(_currentCardIndex + 1) / _currentDeck.Count * 100, 1) : 0;

    protected override void OnInitialized()
    {
        _gameCategoryId = GameTopicOfTheDay.Id;
        ResetDeck();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            try
            {
                var stored = await JS.InvokeAsync<string?>("localStorage.getItem", "toeic_learned_words");
                if (!string.IsNullOrEmpty(stored))
                {
                    var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(stored);
                    if (list != null)
                    {
                        _learnedWords = new HashSet<string>(list);
                        StateHasChanged();
                    }
                }
            }
            catch { }

            _ = CheckLoginAndLoad();
        }
    }

    private async Task CheckLoginAndLoad()
    {
        var token = await BrokerAuth.GetTokenAsync();
        _isLoggedIn = !string.IsNullOrEmpty(token);
        StateHasChanged();
        if (_isLoggedIn)
        {
            await LoadDailyVocab();
            await LoadStreak();
        }
    }

    private async Task LoadDailyVocab()
    {
        _dailyLoading = true;
        _dailyGameStarted = false;
        _dailyCardIndex = 0;
        _isDailyFlipped = false;
        StateHasChanged();

        try
        {
            _dailyResult = await DailyVocabService.GetTodayAsync();
        }
        catch (Exception ex)
        {
            _dailyResult = new DailyVocabResult { Error = ex.Message };
        }

        _dailyLoading = false;
        StateHasChanged();
    }

    private async Task LoadStreak()
    {
        try
        {
            var history = await DailyVocabService.GetHistoryAsync();
            _dailyStreak = DailyVocabService.GetStreak(history);
            StateHasChanged();
        }
        catch { }
    }

    private void ToggleDailyFlip() => _isDailyFlipped = !_isDailyFlipped;

    private void NextDailyCard()
    {
        if (_dailyResult != null && _dailyCardIndex < _dailyResult.Words.Count - 1)
        {
            _dailyCardIndex++;
            _isDailyFlipped = false;
        }
    }

    private void PrevDailyCard()
    {
        if (_dailyCardIndex > 0)
        {
            _dailyCardIndex--;
            _isDailyFlipped = false;
        }
    }

    private void StartDailyGame()
    {
        _dailyGameStarted = true;
    }

    private void ResetDeck()
    {
        if (_selectedFlashcardCategory == "all")
        {
            _currentDeck = AllWords.ToList();
        }
        else if (_selectedFlashcardCategory == "unlearned")
        {
            _currentDeck = AllWords.Where(w => !_learnedWords.Contains(w.En)).ToList();
        }
        else if (_selectedFlashcardCategory == "learned")
        {
            _currentDeck = AllWords.Where(w => _learnedWords.Contains(w.En)).ToList();
        }
        else
        {
            var cat = Data.VocabCategories.FirstOrDefault(c => c.Id == _selectedFlashcardCategory);
            _currentDeck = cat != null ? cat.Items.ToList() : AllWords.ToList();
        }
        _currentCardIndex = 0;
        _isFlipped = false;
    }

    private void HandleKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "ArrowRight" || e.Key == "PageDown")
        {
            NextCard();
        }
        else if (e.Key == "ArrowLeft" || e.Key == "PageUp")
        {
            PrevCard();
        }
        else if (e.Key == " " || e.Key == "ArrowUp" || e.Key == "ArrowDown")
        {
            ToggleFlip();
        }
        else if (e.Key == "m" || e.Key == "M" || e.Key == "Enter")
        {
            if (CurrentWord != null) ToggleLearned(CurrentWord.En);
        }
    }

    private void ShuffleDeck()
    {
        var rng = new Random();
        _currentDeck = _currentDeck.OrderBy(x => rng.Next()).ToList();
        _currentCardIndex = 0;
        _isFlipped = false;
    }

    private void ToggleFlip() => _isFlipped = !_isFlipped;

    private void NextCard()
    {
        if (_currentCardIndex < _currentDeck.Count - 1)
        {
            _currentCardIndex++;
            _isFlipped = false;
        }
    }

    private void PrevCard()
    {
        if (_currentCardIndex > 0)
        {
            _currentCardIndex--;
            _isFlipped = false;
        }
    }

    private void ToggleLearned(string en)
    {
        if (!_learnedWords.Remove(en)) _learnedWords.Add(en);
        _ = SaveLearnedAsync();
    }

    private async Task SaveLearnedAsync()
    {
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(_learnedWords);
            await JS.InvokeVoidAsync("localStorage.setItem", "toeic_learned_words", json);
        }
        catch { }
    }

    private async Task PlayAudio(string text)
    {
        await OnSpeak.InvokeAsync(text);
    }

    // Topic Audio Lesson (Shadowing Player) state and handlers
    private DotNetObjectReference<ToeicVocabTab>? _audioDotNetRef;
    private bool _showAudioPlayer = false;
    private bool _audioIsPlaying = false;
    private bool _audioIsPaused = false;
    private int _audioCurrentIndex = 0;
    private string _audioPhase = "idle";
    private string _audioCatId = "";
    private string _audioMode = "en_vi_ex";
    private double _audioRate = 0.9;
    private int _audioRepeatWord = 1;
    private int _audioShadowPauseMs = 1500;
    private bool _audioLoopAll = false;
    private bool _audioUnlearnedOnly = false;
    private bool _audioSupported = true;
    private bool _audioHasVi = true;
    private List<ToeicWordItem> _audioPlaylist = new();

    private ToeicWordItem? AudioCurrentWord =>
        _audioCurrentIndex >= 0 && _audioCurrentIndex < _audioPlaylist.Count
            ? _audioPlaylist[_audioCurrentIndex]
            : null;

    private async Task SwitchVocabMode(string mode)
    {
        if (_vocabMode != mode && _audioIsPlaying)
        {
            await StopAudioLesson();
        }
        _vocabMode = mode;
    }

    private async Task EnsureAudioInitializedAsync()
    {
        if (_audioDotNetRef == null)
        {
            _audioDotNetRef = DotNetObjectReference.Create(this);
            try
            {
                await JS.InvokeVoidAsync("ToeicAudio.init", _audioDotNetRef);
            }
            catch { }
        }

        try
        {
            var status = await JS.InvokeAsync<AudioVoiceStatus>("ToeicAudio.checkVoices");
            _audioSupported = status.Supported;
            _audioHasVi = status.HasVi;
        }
        catch { }
    }

    private async Task SelectVocabCategory(string catId)
    {
        if (_selectedCatId != catId)
        {
            _selectedCatId = catId;
            if (_audioIsPlaying)
            {
                await StopAudioLesson();
            }
            var cat = Data.VocabCategories.FirstOrDefault(c => c.Id == catId);
            if (cat != null && _showAudioPlayer)
            {
                RebuildPlaylist(cat);
                _audioCurrentIndex = 0;
            }
        }
    }

    private void RebuildPlaylist(ToeicVocabCategory cat)
    {
        _audioCatId = cat.Id;
        _audioPlaylist = _audioUnlearnedOnly
            ? cat.Items.Where(w => !_learnedWords.Contains(w.En)).ToList()
            : cat.Items.ToList();
    }

    private async Task ToggleAudioPlayer(ToeicVocabCategory cat)
    {
        _showAudioPlayer = !_showAudioPlayer;
        if (_showAudioPlayer)
        {
            await EnsureAudioInitializedAsync();
            RebuildPlaylist(cat);
            if (!_audioIsPlaying) _audioCurrentIndex = 0;
        }
        else if (_audioIsPlaying)
        {
            await StopAudioLesson();
        }
    }

    private async Task StartAudioLesson(ToeicVocabCategory cat, int startIndex)
    {
        await EnsureAudioInitializedAsync();
        RebuildPlaylist(cat);
        if (_audioPlaylist.Count == 0 || !_audioSupported) return;

        var safeIndex = Math.Clamp(startIndex, 0, _audioPlaylist.Count - 1);
        _audioCurrentIndex = safeIndex;
        _audioIsPlaying = true;
        _audioIsPaused = false;
        _audioPhase = "en";

        var payload = _audioPlaylist.Select(w => new { en = w.En, vi = w.Vi, example = w.Example }).ToList();
        var opts = BuildAudioOptions();
        await JS.InvokeVoidAsync("ToeicAudio.startLesson", payload, opts, safeIndex);
    }

    private async Task PlayLessonFromWord(ToeicVocabCategory cat, ToeicWordItem word)
    {
        _showAudioPlayer = true;
        RebuildPlaylist(cat);
        var idx = _audioPlaylist.FindIndex(w => string.Equals(w.En, word.En, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            // Fallback to full category list if word is not in unlearned filter
            _audioUnlearnedOnly = false;
            RebuildPlaylist(cat);
            idx = _audioPlaylist.FindIndex(w => string.Equals(w.En, word.En, StringComparison.OrdinalIgnoreCase));
        }
        await StartAudioLesson(cat, Math.Max(0, idx));
    }

    private async Task PauseAudioLesson()
    {
        await JS.InvokeVoidAsync("ToeicAudio.pause");
    }

    private async Task ResumeAudioLesson()
    {
        await JS.InvokeVoidAsync("ToeicAudio.resume");
    }

    private async Task StopAudioLesson()
    {
        _audioIsPlaying = false;
        _audioIsPaused = false;
        _audioPhase = "idle";
        try
        {
            await JS.InvokeVoidAsync("ToeicAudio.stop");
        }
        catch { }
    }

    private async Task PrevAudioWord()
    {
        if (_audioCurrentIndex > 0)
        {
            await JS.InvokeVoidAsync("ToeicAudio.jumpToWord", _audioCurrentIndex - 1);
        }
    }

    private async Task NextAudioWord()
    {
        if (_audioCurrentIndex < _audioPlaylist.Count - 1)
        {
            await JS.InvokeVoidAsync("ToeicAudio.jumpToWord", _audioCurrentIndex + 1);
        }
    }

    private object BuildAudioOptions() => new
    {
        mode = _audioMode,
        rate = _audioRate,
        repeatWord = _audioRepeatWord,
        shadowPauseMs = _audioShadowPauseMs,
        loopAll = _audioLoopAll
    };

    private async Task SyncAudioOptionsAsync()
    {
        if (_audioDotNetRef != null)
        {
            await JS.InvokeVoidAsync("ToeicAudio.updateOptions", BuildAudioOptions());
        }
    }

    private async Task OnAudioModeChanged(ChangeEventArgs e)
    {
        _audioMode = e.Value?.ToString() ?? "en_vi_ex";
        await SyncAudioOptionsAsync();
    }

    private async Task OnAudioRateChanged(ChangeEventArgs e)
    {
        if (double.TryParse(e.Value?.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var rate))
        {
            _audioRate = rate;
            await SyncAudioOptionsAsync();
        }
    }

    private async Task OnAudioRepeatChanged(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var rep))
        {
            _audioRepeatWord = rep;
            await SyncAudioOptionsAsync();
        }
    }

    private async Task OnAudioPauseChanged(ChangeEventArgs e)
    {
        if (int.TryParse(e.Value?.ToString(), out var pauseMs))
        {
            _audioShadowPauseMs = pauseMs;
            await SyncAudioOptionsAsync();
        }
    }

    private async Task ToggleAudioLoop()
    {
        _audioLoopAll = !_audioLoopAll;
        await SyncAudioOptionsAsync();
    }

    private async Task ToggleAudioScope(ToeicVocabCategory cat)
    {
        _audioUnlearnedOnly = !_audioUnlearnedOnly;
        if (_audioIsPlaying)
        {
            await StopAudioLesson();
        }
        RebuildPlaylist(cat);
        _audioCurrentIndex = 0;
    }

    private string GetAudioPhaseLabel() => _audioIsPaused ? L["ToeicVocab_PhasePaused"].Value : _audioPhase switch
    {
        "transition" => "Next word...",
        "en" => L["ToeicVocab_PhaseEn"].Value,
        "vi" => L["ToeicVocab_PhaseVi"].Value,
        "example" => L["ToeicVocab_PhaseExample"].Value,
        "shadow" => L["ToeicVocab_PhaseShadow"].Value,
        _ => L["ToeicVocab_PhasePlaying"].Value
    };

    [JSInvokable]
    public void OnAudioProgress(int wordIndex, string phase, bool isPlaying, bool isPaused)
    {
        _audioCurrentIndex = wordIndex;
        _audioPhase = phase;
        _audioIsPlaying = isPlaying;
        _audioIsPaused = isPaused;
        InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public void OnAudioCompleted()
    {
        _audioIsPlaying = false;
        _audioIsPaused = false;
        _audioPhase = "idle";
        InvokeAsync(StateHasChanged);
    }

    [JSInvokable]
    public void OnVoicesUpdated(AudioVoiceStatus status)
    {
        _audioSupported = status.Supported;
        _audioHasVi = status.HasVi;
        InvokeAsync(StateHasChanged);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await JS.InvokeVoidAsync("ToeicAudio.dispose");
        }
        catch { }
        _audioDotNetRef?.Dispose();
        _audioDotNetRef = null;
    }

    public sealed class AudioVoiceStatus
    {
        public bool Supported { get; set; }
        public bool HasEn { get; set; }
        public bool HasVi { get; set; }
    }
}
