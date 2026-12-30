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
using Microsoft.Extensions.Localization;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages.SpeakingTabs;

public partial class IdiomsTab : IDisposable
{
    public const string LearnedKey = "speaking_idiom_learned";
    public const string SrsKey = "speaking_idiom_srs";

    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ICultureService CultureService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter] public Func<string, Task>? Speak { get; set; }

    private SpeakingIdiomData? _data;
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
    private int _refPage = 1;
    private const int RefPageSize = 20;

    private string _practiceTab = "quiz";
    private List<IdiomQuestion> _quiz = new();
    private int _quizIndex;
    private List<int> _quizPicks = new();
    private int _quizCorrectCount;
    private bool _quizFinished;

    private Dictionary<string, SrsEntry> _srs = new();
    private List<SpeakingIdiomItem> _srsQueue = new();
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
            var file = CultureService.IsEnglish ? "speaking-idioms.en.json" : "speaking-idioms.vi.json";
            _data = await Http.GetFromJsonAsync<SpeakingIdiomData>($"sample-data/{file}?v={DateTime.UtcNow.Ticks}");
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

    private List<SpeakingIdiomItem> Deck
    {
        get
        {
            IEnumerable<SpeakingIdiomItem> q = _data?.Items ?? new();
            if (_filter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_filter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            if (_hideLearned) q = q.Where(i => !_learned.Contains(i.Id));
            return q.ToList();
        }
    }

    private SpeakingIdiomItem? CurrentCard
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

    private List<SpeakingIdiomItem> RefFiltered
    {
        get
        {
            IEnumerable<SpeakingIdiomItem> q = _data?.Items ?? new();
            if (_refFilter == "unlearned") q = q.Where(i => !_learned.Contains(i.Id));
            else if (_refFilter == "learned") q = q.Where(i => _learned.Contains(i.Id));
            var term = Normalize(_search).Trim();
            if (term.Length > 0)
                q = q.Where(i => Normalize($"{i.Number} {i.Idiom} {i.Meaning} {i.Example}").Contains(term));
            return q.ToList();
        }
    }

    private int RefTotalPages => Math.Max(1, (int)Math.Ceiling(RefFiltered.Count / (double)RefPageSize));
    private int RefPage => Math.Clamp(_refPage, 1, RefTotalPages);

    private List<SpeakingIdiomItem> PagedRef =>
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
        _quiz = SpeakingIdiomQuizBuilder.BuildSession(_data, SpeakingIdiomQuizBuilder.DefaultSessionSize, Random.Shared);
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

    private string KindLabel(IdiomQuestionKind kind) => kind switch
    {
        IdiomQuestionKind.IdiomToMeaning => L["SpeakingIdioms_KindIdiomToMeaning"],
        IdiomQuestionKind.MeaningToIdiom => L["SpeakingIdioms_KindMeaningToIdiom"],
        _ => L["SpeakingIdioms_KindCloze"]
    };

    private string OptionClass(IdiomQuestion q, int i)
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

    private static List<(string Text, bool Match)> SplitExample(string? example, string? highlight)
    {
        var text = example ?? "";
        if (text.Length == 0) return new();
        var target = (highlight ?? "").Trim();
        if (target.Length == 0) return new() { (text, false) };

        var parts = new List<(string Text, bool Match)>();
        var start = 0;
        while (start < text.Length)
        {
            var idx = text.IndexOf(target, start, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                parts.Add((text[start..], false));
                break;
            }
            if (idx > start) parts.Add((text[start..idx], false));
            parts.Add((text.Substring(idx, target.Length), true));
            start = idx + target.Length;
        }
        if (parts.Count == 0) parts.Add((text, false));
        return parts;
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
