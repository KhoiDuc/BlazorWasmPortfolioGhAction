using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Localization;
using BlazorWasmPortfolioGhAction.Services.Speaking;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.SpeakingTabs;

public partial class CollocationsTab : IDisposable
{
    public const string LearnedKey = "speaking_collocation_learned";
    public const string SrsKey = "speaking_collocation_srs";

    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ICultureService CultureService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter] public Func<string, Task>? Speak { get; set; }

    private static readonly string[] Levels = { "A1-A2", "B1-B2", "C1-C2" };

    private SpeakingCollocationData? _data;
    private bool _loading = true;
    private bool _error;

    private string _view = "cards";
    private string _filter = "all";
    private bool _hideLearned;
    private bool _reverse;
    private string _topicFilter = "all";
    private string _levelFilter = "all";
    private bool _shuffleOn;
    private int _shuffleSeed;
    private int _cardIndex;
    private bool _flipped;
    private HashSet<string> _learned = new(StringComparer.OrdinalIgnoreCase);

    private string _search = "";
    private string _refFilter = "all";
    private string _refTopic = "all";
    private string _refLevel = "all";
    private int _refPage = 1;
    private const int RefPageSize = 20;

    private string _practiceTab = "quiz";
    private List<CollocationQuestion> _quiz = new();
    private int _quizIndex;
    private List<int> _quizPicks = new();
    private int _quizCorrectCount;
    private bool _quizFinished;

    private Dictionary<string, SrsEntry> _srs = new();
    private List<SpeakingCollocationItem> _srsQueue = new();
    private bool _srsFlipped;
    private int _srsDone;

    protected override async Task OnInitializedAsync()
    {
        CultureService.CultureChanged += OnCultureChanged;
        await LoadDataAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        await LoadProgressAsync();
        StateHasChanged();
    }

    public void Dispose()
    {
        CultureService.CultureChanged -= OnCultureChanged;
    }

    private void OnCultureChanged() => _ = InvokeAsync(async () =>
    {
        await LoadDataAsync();
        StateHasChanged();
    });

    private async Task LoadDataAsync()
    {
        _loading = true;
        _error = false;
        try
        {
            var file = CultureService.IsEnglish ? "speaking-collocations.en.json" : "speaking-collocations.vi.json";
            _data = await Http.GetFromJsonAsync<SpeakingCollocationData>($"sample-data/{file}?v={DateTime.UtcNow.Ticks}");
            if (_data is null)
            {
                _error = true;
            }
            else
            {
                _cardIndex = 0;
                _flipped = false;
                _refPage = 1;
                ResetPracticeState();
            }
        }
        catch
        {
            _error = true;
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task LoadProgressAsync()
    {
        try
        {
            var learnedRaw = await JS.InvokeAsync<string?>("localStorage.getItem", LearnedKey);
            if (!string.IsNullOrEmpty(learnedRaw))
            {
                var list = JsonSerializer.Deserialize<List<string>>(learnedRaw);
                if (list != null) _learned = new HashSet<string>(list, StringComparer.OrdinalIgnoreCase);
            }
        }
        catch { }

        try
        {
            var srsRaw = await JS.InvokeAsync<string?>("localStorage.getItem", SrsKey);
            if (!string.IsNullOrEmpty(srsRaw))
                _srs = JsonSerializer.Deserialize<Dictionary<string, SrsEntry>>(srsRaw) ?? new();
        }
        catch { _srs = new(); }
    }

    private void ResetPracticeState()
    {
        _quiz = new();
        _quizIndex = 0;
        _quizPicks = new();
        _quizCorrectCount = 0;
        _quizFinished = false;
        _srsQueue = new();
        _srsFlipped = false;
        _srsDone = 0;
    }

    // ── Cards deck ──────────────────────────────────────────────────────────

    private List<SpeakingCollocationItem> Deck
    {
        get
        {
            IEnumerable<SpeakingCollocationItem> q = _data?.Items ?? new();
            if (_topicFilter != "all") q = q.Where(i => i.TopicId == _topicFilter);
            if (_levelFilter != "all") q = q.Where(i => i.Level == _levelFilter);
            if (_filter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_filter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            if (_hideLearned) q = q.Where(i => !_learned.Contains(i.Id));
            var list = q.ToList();
            if (_shuffleOn) list = list.OrderBy(i => StableHash(i.Id + ":" + _shuffleSeed)).ToList();
            return list;
        }
    }

    private SpeakingCollocationItem? CurrentCard
    {
        get
        {
            var deck = Deck;
            if (deck.Count == 0) return null;
            if (_cardIndex >= deck.Count) _cardIndex = deck.Count - 1;
            if (_cardIndex < 0) _cardIndex = 0;
            return deck[_cardIndex];
        }
    }

    private void ResetDeck()
    {
        _cardIndex = 0;
        _flipped = false;
    }

    private void SetFilter(string filter)
    {
        _filter = filter;
        ResetDeck();
    }

    private void SetLevel(string level)
    {
        _levelFilter = level;
        ResetDeck();
    }

    private void SetRefLevel(string level)
    {
        _refLevel = level;
        _refPage = 1;
    }

    private void ToggleHideLearned()
    {
        _hideLearned = !_hideLearned;
        ResetDeck();
    }

    private void ToggleReverse()
    {
        _reverse = !_reverse;
        _flipped = false;
    }

    private void ToggleShuffle()
    {
        _shuffleOn = !_shuffleOn;
        _shuffleSeed = Random.Shared.Next();
        ResetDeck();
    }

    private void ToggleFlip() => _flipped = !_flipped;

    private void PrevCard()
    {
        if (_cardIndex > 0) _cardIndex--;
        _flipped = false;
    }

    private void NextCard()
    {
        var deck = Deck;
        if (_cardIndex + 1 < deck.Count) _cardIndex++;
        _flipped = false;
    }

    private async Task ToggleLearned(string id)
    {
        if (!_learned.Remove(id)) _learned.Add(id);
        await SaveLearnedAsync();
    }

    private async Task SaveLearnedAsync()
    {
        try
        {
            await JS.InvokeVoidAsync("localStorage.setItem", LearnedKey, JsonSerializer.Serialize(_learned.OrderBy(x => x).ToList()));
        }
        catch { }
    }

    // ── Reference ──────────────────────────────────────────────────────────

    private List<SpeakingCollocationItem> RefFiltered
    {
        get
        {
            IEnumerable<SpeakingCollocationItem> q = _data?.Items ?? new();
            if (_refTopic != "all") q = q.Where(i => i.TopicId == _refTopic);
            if (_refLevel != "all") q = q.Where(i => i.Level == _refLevel);
            if (_refFilter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_refFilter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            var term = Normalize(_search).Trim();
            if (term.Length > 0)
                q = q.Where(i => Normalize($"{i.Number} {i.Collocation} {i.Meaning} {i.Topic} {i.Level}").Contains(term));
            return q.ToList();
        }
    }

    private int RefTotalPages => Math.Max(1, (int)Math.Ceiling(RefFiltered.Count / (double)RefPageSize));
    private int RefPage => Math.Clamp(_refPage, 1, RefTotalPages);

    private List<SpeakingCollocationItem> PagedRef =>
        RefFiltered.Skip((RefPage - 1) * RefPageSize).Take(RefPageSize).ToList();

    private void SetRefFilter(string filter)
    {
        _refFilter = filter;
        _refPage = 1;
    }

    private void ResetRefPage() => _refPage = 1;

    private void GoToRefPage(int page) => _refPage = Math.Clamp(page, 1, RefTotalPages);

    private List<int> RefPageWindow
    {
        get
        {
            var total = RefTotalPages;
            if (total <= 7) return Enumerable.Range(1, total).ToList();

            var window = new List<int> { 1 };
            var start = Math.Max(2, RefPage - 1);
            var end = Math.Min(total - 1, RefPage + 1);
            if (start > 2) window.Add(0);
            for (var i = start; i <= end; i++) window.Add(i);
            if (end < total - 1) window.Add(0);
            window.Add(total);
            return window;
        }
    }

    // ── Quiz ───────────────────────────────────────────────────────────────

    private void StartQuiz()
    {
        if (_data is null) return;
        _quiz = SpeakingCollocationQuizBuilder.BuildSession(_data, SpeakingCollocationQuizBuilder.DefaultSessionSize, Random.Shared);
        _quizIndex = 0;
        _quizPicks = Enumerable.Repeat(-1, _quiz.Count).ToList();
        _quizCorrectCount = 0;
        _quizFinished = false;
    }

    private void SelectOption(int optionIndex)
    {
        if (_quiz.Count == 0 || _quizIndex >= _quiz.Count) return;
        if (_quizPicks.Count <= _quizIndex || _quizPicks[_quizIndex] >= 0) return;
        _quizPicks[_quizIndex] = optionIndex;
        if (optionIndex == _quiz[_quizIndex].CorrectIndex) _quizCorrectCount++;
    }

    private void NextQuiz()
    {
        if (_quiz.Count == 0) return;
        if (_quizIndex + 1 >= _quiz.Count)
        {
            _quizFinished = true;
            return;
        }
        _quizIndex++;
    }

    private string KindLabel(CollocationQuestionKind kind) => kind switch
    {
        CollocationQuestionKind.CollocationToMeaning => L["SpeakingCollocations_KindCollocationToMeaning"],
        CollocationQuestionKind.MeaningToCollocation => L["SpeakingCollocations_KindMeaningToCollocation"],
        _ => L["SpeakingCollocations_KindMissingWord"]
    };

    private string OptionClass(CollocationQuestion q, int i)
    {
        if (_quizPicks.Count <= _quizIndex || _quizPicks[_quizIndex] < 0) return "";
        if (i == q.CorrectIndex) return "correct";
        if (i == _quizPicks[_quizIndex]) return "wrong";
        return "muted";
    }

    // ── SRS ────────────────────────────────────────────────────────────────

    private int SrsDueCount => (_data?.Items ?? new()).Count(c => _srs.TryGetValue(c.Id, out var e) && SrsScheduler.IsDue(e.Due, DateTime.UtcNow));
    private int SrsNewCount => (_data?.Items ?? new()).Count(c => !_srs.ContainsKey(c.Id));
    private int SrsScheduledCount => _srs.Count;

    private void StartSrsSession()
    {
        _srsFlipped = false;
        _srsDone = 0;
        _srsQueue = (_data?.Items ?? new())
            .Where(c => _srs.TryGetValue(c.Id, out var e) && SrsScheduler.IsDue(e.Due, DateTime.UtcNow))
            .ToList();
        if (_srsQueue.Count == 0) StartSrsNewBatch();
    }

    private void StartSrsNewBatch()
    {
        _srsFlipped = false;
        _srsDone = 0;
        _srsQueue = (_data?.Items ?? new()).Where(c => !_srs.ContainsKey(c.Id)).Take(10).ToList();
    }

    private async Task GradeSrs(int grade)
    {
        if (_srsQueue.Count == 0) return;
        var card = _srsQueue[0];
        if (!_srs.TryGetValue(card.Id, out var entry))
        {
            entry = new SrsEntry();
            _srs[card.Id] = entry;
        }
        var (stage, due) = SrsScheduler.Next(entry.Stage, grade, DateTime.UtcNow);
        entry.Stage = stage;
        entry.Due = due;
        if (grade == 0) entry.Lapses++;

        _srsQueue.RemoveAt(0);
        _srsDone++;
        _srsFlipped = false;

        try
        {
            await JS.InvokeVoidAsync("localStorage.setItem", SrsKey, JsonSerializer.Serialize(_srs));
        }
        catch { }
    }

    private async Task ResetSrs()
    {
        _srs = new();
        _srsQueue = new();
        _srsFlipped = false;
        _srsDone = 0;
        try
        {
            await JS.InvokeVoidAsync("localStorage.removeItem", SrsKey);
        }
        catch { }
    }

    private void ToggleSrsFlip() => _srsFlipped = !_srsFlipped;

    // ── Navigation / helpers ───────────────────────────────────────────────

    private void SetView(string view)
    {
        _view = view;
        if (view == "practice")
        {
            _practiceTab = "quiz";
            if (_quiz.Count == 0 && !_quizFinished) StartQuiz();
        }
    }

    private void SetPracticeTab(string tab)
    {
        _practiceTab = tab;
        if (tab == "quiz")
        {
            if (_quiz.Count == 0 && !_quizFinished) StartQuiz();
        }
        else if (tab == "srs")
        {
            StartSrsSession();
        }
    }

    private Task SpeakAsync(string text) => Speak is null ? Task.CompletedTask : Speak(text);

    private void ClearSearch()
    {
        _search = "";
        _refPage = 1;
    }

    private void OnCardKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter" || e.Key == " ")
        {
            ToggleFlip();
        }
        else if (e.Key == "ArrowRight")
        {
            NextCard();
        }
        else if (e.Key == "ArrowLeft")
        {
            PrevCard();
        }
    }

    private void OnSrsKeyDown(KeyboardEventArgs e)
    {
        if (e.Key == "Enter" || e.Key == " ")
        {
            ToggleSrsFlip();
        }
    }

    private static uint StableHash(string s)
    {
        uint hash = 2166136261;
        foreach (var ch in s)
        {
            hash ^= ch;
            hash *= 16777619;
        }
        return hash;
    }

    private static string Normalize(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var formD = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        }
        return sb.ToString().Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
    }
}
