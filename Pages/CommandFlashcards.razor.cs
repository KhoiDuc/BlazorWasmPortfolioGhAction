using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using BlazorWasmPortfolioGhAction.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Pages;

public partial class CommandFlashcards : CultureAwareComponent
{
    [Inject] private HttpClient Http { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private FlashcardData? _data;
    private bool _isLoading = true;

    private string _selectedDeckId = "all";
    private string _direction = "cmd-to-expl"; // "cmd-to-expl" | "expl-to-cmd"
    private bool _isPlaylistMode = false;

    // Flip card state
    private List<Flashcard> _deck = new();
    private int _currentIndex = 0;
    private bool _isFlipped = false;
    private static readonly Random _rng = new();
    private HashSet<string> _mastered = new();

    // Playlist state
    private bool _isPlaying = false;
    private int _playlistIndex = 0;
    private float _rate = 0.9f;
    private DotNetObjectReference<CommandFlashcards>? _dotNetRef;

    private double ProgressPercentage => _deck.Count == 0 ? 0 : Math.Round((double)(_currentIndex + 1) / _deck.Count * 100, 1);
    private Flashcard? _currentCard => _deck.Count > 0 && _currentIndex < _deck.Count ? _deck[_currentIndex] : null;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _data = await Http.GetFromJsonAsync<FlashcardData>("sample-data/command-flashcards.json");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading flashcards: {ex.Message}");
        }
        _isLoading = false;
        ResetDeck();
    }

    private const string MasteredKey = "cmd_flashcards_mastered";

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender) return;
        _dotNetRef = DotNetObjectReference.Create(this);
        try
        {
            var raw = await JS.InvokeAsync<string?>("localStorage.getItem", MasteredKey);
            var ids = string.IsNullOrEmpty(raw) ? null : JsonSerializer.Deserialize<List<string>>(raw);
            if (ids is { Count: > 0 })
            {
                _mastered = new HashSet<string>(ids);
                StateHasChanged();
            }
        }
        catch { }
    }

    private async Task SaveMasteredAsync()
    {
        try { await JS.InvokeVoidAsync("localStorage.setItem", MasteredKey, JsonSerializer.Serialize(_mastered)); }
        catch { }
    }

    private IEnumerable<Flashcard> AllCards => _data?.Decks.SelectMany(d => d.Cards) ?? Enumerable.Empty<Flashcard>();
    private int TotalCards => AllCards.Count();

    private void ResetDeck()
    {
        if (_data == null) return;

        IEnumerable<Flashcard> source = _selectedDeckId == "all"
            ? AllCards
            : _data.Decks.FirstOrDefault(d => d.Id == _selectedDeckId)?.Cards ?? AllCards;

        _deck = source.ToList();
        _currentIndex = 0;
        _isFlipped = false;
    }

    private void FlipCard() => _isFlipped = !_isFlipped;

    private void MoveCard(int delta)
    {
        if (!_deck.Any()) return;
        _currentIndex = (_currentIndex + delta + _deck.Count) % _deck.Count;
        _isFlipped = false;
    }

    private void ShuffleDeck()
    {
        if (!_deck.Any()) return;
        _deck = _deck.OrderBy(_ => _rng.Next()).ToList();
        _currentIndex = 0;
        _isFlipped = false;
    }

    private void ToggleMastered()
    {
        if (_currentCard == null) return;
        if (_mastered.Contains(_currentCard.Id))
            _mastered.Remove(_currentCard.Id);
        else
            _mastered.Add(_currentCard.Id);
        _ = SaveMasteredAsync();
    }

    private async Task Speak(string text, string lang = "en-US")
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        try
        {
            await JS.InvokeVoidAsync("eval",
                $"speechSynthesis.cancel();var u=new SpeechSynthesisUtterance({JsonSerializer.Serialize(text)});u.lang={JsonSerializer.Serialize(lang)};u.rate={_rate};speechSynthesis.speak(u)");
        }
        catch { }
    }

    // Read command in English (commands are language-neutral but TTS reads symbols better in en-US)
    private Task SpeakCommand() => Speak(_currentCard?.Command ?? "", "en-US");

    // Read explanation in Vietnamese
    private Task SpeakExplanation()
    {
        var text = CultureService.IsEnglish ? _currentCard?.Explanation : _currentCard?.ExplanationVi;
        return Speak(text ?? "", "vi-VN");
    }

    private string DeckIcon(string deckId) => _data?.Decks.FirstOrDefault(d => d.Id == deckId)?.Icon ?? "bi-collection";
    private string DeckColor(string deckId) => _data?.Decks.FirstOrDefault(d => d.Id == deckId)?.Color ?? "#6366f1";
    private string DeckTitle(FlashcardDeck d) => CultureService.IsEnglish ? d.Title : d.TitleVi;

    // === Playlist Mode ===
    private async Task StartPlaylist()
    {
        if (!_deck.Any()) return;
        _isPlaylistMode = true;
        _isPlaying = true;
        _playlistIndex = 0;
        await PlayCurrentInPlaylist();
    }

    private async Task PlayCurrentInPlaylist()
    {
        if (!_isPlaying || _playlistIndex >= _deck.Count) return;
        var card = _deck[_playlistIndex];
        StateHasChanged();

        // Read command
        await Speak(card.Command, "en-US");

        // Wait for speech to finish, then read explanation
        await Task.Delay(EstimateSpeechMs(card.Command) + 500);
        if (!_isPlaying) return;

        var expl = CultureService.IsEnglish ? card.Explanation : card.ExplanationVi;
        await Speak(expl, "vi-VN");

        await Task.Delay(EstimateSpeechMs(expl) + 800);
        if (!_isPlaying) return;

        _playlistIndex++;
        if (_playlistIndex >= _deck.Count)
        {
            _isPlaying = false;
            _isPlaylistMode = false;
            StateHasChanged();
            return;
        }
        await PlayCurrentInPlaylist();
    }

    private static int EstimateSpeechMs(string text) =>
        Math.Max(1500, (int)(text.Length * 55 / 0.9));

    private void PausePlaylist()
    {
        _isPlaying = false;
        try { JS.InvokeVoidAsync("speechSynthesis.cancel"); } catch { }
    }

    private void ResumePlaylist()
    {
        _isPlaying = true;
        _ = PlayCurrentInPlaylist();
    }

    private void StopPlaylist()
    {
        _isPlaying = false;
        _isPlaylistMode = false;
        _playlistIndex = 0;
        try { JS.InvokeVoidAsync("speechSynthesis.cancel"); } catch { }
    }

    private void PlaylistNext()
    {
        if (_playlistIndex < _deck.Count - 1) _playlistIndex++;
        if (_isPlaying) { StopPlaylist(); _ = StartPlaylistFromCurrent(); }
    }

    private void PlaylistPrev()
    {
        if (_playlistIndex > 0) _playlistIndex--;
        if (_isPlaying) { StopPlaylist(); _ = StartPlaylistFromCurrent(); }
    }

    private async Task StartPlaylistFromCurrent()
    {
        _isPlaying = true;
        _isPlaylistMode = true;
        await PlayCurrentInPlaylist();
    }

    public override void Dispose()
    {
        try { JS.InvokeVoidAsync("speechSynthesis.cancel"); } catch { }
        _dotNetRef?.Dispose();
        base.Dispose();
    }
}
