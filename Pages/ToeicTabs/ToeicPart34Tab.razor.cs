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
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.ToeicTabs;

public partial class ToeicPart34Tab : IDisposable
{
    public const string LearnedKey = "toeic_part34_learned";
    public const string SrsKey = "toeic_part34_srs";

    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ICultureService CultureService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter] public EventCallback<string> OnSpeak { get; set; }

    private ToeicPart34Data? _data;
    private bool _loading = true;
    private bool _error;

    private string _view = "cards";
    private string _filter = "all";
    private bool _hideLearned;
    private bool _reverse;
    private int _cardIndex;
    private bool _flipped;
    private HashSet<string> _learned = new(StringComparer.OrdinalIgnoreCase);

    private string _search = "";
    private string _refFilter = "all";

    private string _practiceTab = "quiz";
    private List<Part34Question> _quiz = new();
    private int _quizIndex;
    private List<int> _quizPicks = new();
    private int _quizCorrectCount;
    private bool _quizFinished;

    private Dictionary<string, SrsEntry> _srs = new();
    private List<ToeicPart34Item> _srsQueue = new();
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
            var file = CultureService.IsEnglish ? "toeic-part34.en.json" : "toeic-part34.vi.json";
            _data = await Http.GetFromJsonAsync<ToeicPart34Data>($"sample-data/{file}?v={DateTime.UtcNow.Ticks}");
            if (_data is null)
            {
                _error = true;
            }
            else
            {
                _cardIndex = 0;
                _flipped = false;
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

    private List<ToeicPart34Item> Deck
    {
        get
        {
            IEnumerable<ToeicPart34Item> q = _data?.Items ?? new();
            if (_filter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_filter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            if (_hideLearned) q = q.Where(i => !_learned.Contains(i.Id));
            return q.ToList();
        }
    }

    private ToeicPart34Item? CurrentCard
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

    private void SetFilter(string filter)
    {
        _filter = filter;
        _cardIndex = 0;
        _flipped = false;
    }

    private void ToggleHideLearned()
    {
        _hideLearned = !_hideLearned;
        _cardIndex = 0;
        _flipped = false;
    }

    private void ToggleReverse()
    {
        _reverse = !_reverse;
        _flipped = false;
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
        try
        {
            await JS.InvokeVoidAsync("localStorage.setItem", LearnedKey, JsonSerializer.Serialize(_learned.OrderBy(x => x).ToList()));
        }
        catch { }
        await MarkActivityAsync();
    }

    // ── Reference ──────────────────────────────────────────────────────────

    private List<ToeicPart34Item> RefFiltered
    {
        get
        {
            IEnumerable<ToeicPart34Item> q = _data?.Items ?? new();
            if (_refFilter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_refFilter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            var term = Normalize(_search).Trim();
            if (term.Length > 0)
                q = q.Where(i => Normalize($"{i.Number} {i.Original} {i.Paraphrase} {i.Vi}").Contains(term));
            return q.ToList();
        }
    }

    private void SetRefFilter(string filter) => _refFilter = filter;

    // ── Quiz ───────────────────────────────────────────────────────────────

    private void StartQuiz()
    {
        if (_data is null) return;
        _quiz = ToeicPart34QuizBuilder.BuildSession(_data, ToeicPart34QuizBuilder.DefaultSessionSize, Random.Shared);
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
            _ = MarkActivityAsync();
            return;
        }
        _quizIndex++;
    }

    private string KindLabel(Part34QuestionKind kind) => kind switch
    {
        Part34QuestionKind.OriginalToParaphrase => L["ToeicPart34_KindO2P"],
        Part34QuestionKind.ParaphraseToOriginal => L["ToeicPart34_KindP2O"],
        Part34QuestionKind.MeaningToParaphrase => L["ToeicPart34_KindM2P"],
        _ => L["ToeicPart34_KindM2O"]
    };

    private string OptionClass(Part34Question q, int i)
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
        await MarkActivityAsync();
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

    private async Task MarkActivityAsync()
    {
        try { await JS.InvokeVoidAsync("toeicProgress.markToday"); } catch { }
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
