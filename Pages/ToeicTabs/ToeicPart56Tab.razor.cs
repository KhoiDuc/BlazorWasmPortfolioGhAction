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

public partial class ToeicPart56Tab : IDisposable
{
    public const string LearnedKey = "toeic_part56_learned";
    public const string SrsKey = "toeic_part56_srs";

    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ICultureService CultureService { get; set; } = default!;
    [Inject] private IStringLocalizer<SharedResources> L { get; set; } = default!;

    [Parameter] public EventCallback<string> OnSpeak { get; set; }

    private ToeicPart56Data? _data;
    private bool _loading = true;
    private bool _error;
    private List<ToeicPart56Card> _allCards = new();

    private string _view = "cards";
    private string _filter = "all";
    private bool _hideLearned;
    private int _cardIndex;
    private bool _flipped;
    private HashSet<string> _learned = new(StringComparer.OrdinalIgnoreCase);

    private string _search = "";
    private string _refFilter = "all";

    private string _practiceTab = "quiz";
    private List<Part56Question> _quiz = new();
    private int _quizIndex;
    private List<int> _quizPicks = new();
    private int _quizCorrectCount;
    private bool _quizFinished;

    private Dictionary<string, SrsEntry> _srs = new();
    private List<ToeicPart56Card> _srsQueue = new();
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
            var file = CultureService.IsEnglish ? "toeic-part56.en.json" : "toeic-part56.vi.json";
            _data = await Http.GetFromJsonAsync<ToeicPart56Data>($"sample-data/{file}?v={DateTime.UtcNow.Ticks}");
            if (_data is null)
            {
                _error = true;
            }
            else
            {
                BuildCards();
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

    private void BuildCards()
    {
        if (_data is null)
        {
            _allCards = new();
            return;
        }

        var cards = new List<ToeicPart56Card>();
        foreach (var g in _data.WordGroups)
        {
            var familyText = string.Join(" ", g.Family.Select(f => $"{f.Form} {f.Pos} {f.Meaning}"));
            var collocText = string.Join(" ", g.Collocations.Select(c => $"{c.En} {c.Vi}"));
            var exampleText = string.Join(" ", g.Examples.Select(e => $"{e.En} {e.Vi}"));
            cards.Add(new ToeicPart56Card
            {
                Id = g.Id,
                IsPhrase = false,
                Front = g.Base,
                Pos = g.Pos,
                Meaning = g.Meaning,
                Family = g.Family,
                Collocations = g.Collocations,
                Examples = g.Examples,
                Note = g.Note,
                SearchBlob = Normalize($"{g.Base} {g.Pos} {g.Meaning} {familyText} {collocText} {exampleText} {g.Note}")
            });
        }
        foreach (var p in _data.CommonPhrases)
        {
            var variantsText = string.Join(" ", p.Variants);
            var synText = string.Join(" ", p.Synonyms);
            cards.Add(new ToeicPart56Card
            {
                Id = p.Id,
                IsPhrase = true,
                Front = p.En,
                Pos = p.Pattern ?? "",
                Meaning = p.Vi,
                Variants = p.Variants,
                Synonyms = p.Synonyms,
                Note = p.Note,
                SearchBlob = Normalize($"{p.Number} {p.En} {p.Vi} {variantsText} {synText} {p.Note}")
            });
        }
        _allCards = cards;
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
            {
                _srs = JsonSerializer.Deserialize<Dictionary<string, SrsEntry>>(srsRaw) ?? new();
            }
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

    private List<ToeicPart56Card> Deck
    {
        get
        {
            IEnumerable<ToeicPart56Card> q = _allCards;
            if (_filter == "words") q = q.Where(c => !c.IsPhrase);
            else if (_filter == "phrases") q = q.Where(c => c.IsPhrase);
            if (_hideLearned) q = q.Where(c => !_learned.Contains(c.Id));
            return q.ToList();
        }
    }

    private ToeicPart56Card? CurrentCard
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

    private List<ToeicPart56Card> RefFiltered
    {
        get
        {
            IEnumerable<ToeicPart56Card> q = _allCards;
            if (_refFilter == "words") q = q.Where(c => !c.IsPhrase);
            else if (_refFilter == "phrases") q = q.Where(c => c.IsPhrase);
            var term = Normalize(_search).Trim();
            if (term.Length > 0) q = q.Where(c => c.SearchBlob.Contains(term));
            return q.ToList();
        }
    }

    private void SetRefFilter(string filter) => _refFilter = filter;

    // ── Quiz ───────────────────────────────────────────────────────────────

    private void StartQuiz()
    {
        if (_data is null) return;
        _quiz = ToeicPart56QuizBuilder.BuildSession(_data, ToeicPart56QuizBuilder.DefaultSessionSize, Random.Shared);
        _quizIndex = 0;
        _quizPicks = Enumerable.Repeat(-1, _quiz.Count).ToList();
        _quizCorrectCount = 0;
        _quizFinished = false;
    }

    private void SelectOption(int optionIndex)
    {
        if (_quiz.Count == 0 || _quizIndex >= _quiz.Count) return;
        if (_quizPicks[_quizIndex] >= 0) return;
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

    private string KindLabel(Part56QuestionKind kind) => kind switch
    {
        Part56QuestionKind.PatternCloze => L["ToeicPart56_KindPattern"],
        Part56QuestionKind.MeaningToPhrase => L["ToeicPart56_KindMeaning"],
        Part56QuestionKind.PhraseToMeaning => L["ToeicPart56_KindPhrase"],
        _ => L["ToeicPart56_KindWordForm"]
    };

    private string OptionClass(Part56Question q, int i)
    {
        if (_quizPicks.Count <= _quizIndex || _quizPicks[_quizIndex] < 0) return "";
        if (i == q.CorrectIndex) return "correct";
        if (i == _quizPicks[_quizIndex]) return "wrong";
        return "muted";
    }

    // ── SRS ────────────────────────────────────────────────────────────────

    private int SrsDueCount => _allCards.Count(c => _srs.TryGetValue(c.Id, out var e) && SrsScheduler.IsDue(e.Due, DateTime.UtcNow));
    private int SrsNewCount => _allCards.Count(c => !_srs.ContainsKey(c.Id));
    private int SrsScheduledCount => _srs.Count;

    private void StartSrsSession()
    {
        _srsFlipped = false;
        _srsDone = 0;
        _srsQueue = _allCards
            .Where(c => _srs.TryGetValue(c.Id, out var e) && SrsScheduler.IsDue(e.Due, DateTime.UtcNow))
            .ToList();
        if (_srsQueue.Count == 0) StartSrsNewBatch();
    }

    private void StartSrsNewBatch()
    {
        _srsFlipped = false;
        _srsDone = 0;
        _srsQueue = _allCards.Where(c => !_srs.ContainsKey(c.Id)).Take(10).ToList();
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

    private static string PosCss(string? pos)
    {
        var tokens = (pos ?? "").ToLowerInvariant()
            .Split(new[] { ',', '/', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var t in tokens)
        {
            if (t == "adv") return "adv";
            if (t == "adj") return "adj";
            if (t.StartsWith("v")) return "v";
            if (t == "n") return "n";
        }
        return "";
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
