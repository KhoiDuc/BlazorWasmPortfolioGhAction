using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;
using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class VnNoteRuleServiceTests
{
    private const int H = VnNoteRuleService.Horizon;

    private static List<StockData> Bars(params decimal[] closes) => closes.Select((c, i) => new StockData
    {
        Symbol = "X",
        Date = new DateTime(2026, 1, 1).AddDays(i),
        Close = c, Open = c, High = c, Low = c,
    }).ToList();

    [Fact]
    public void Outcome_thresholds_match_direction_score_v1()
    {
        Assert.Equal(NoteDirection.Up, VnNoteRuleService.Outcome(0.05m));
        Assert.Equal(NoteDirection.Up, VnNoteRuleService.Outcome(0.20m));
        Assert.Equal(NoteDirection.Down, VnNoteRuleService.Outcome(-0.04m));
        Assert.Equal(NoteDirection.Down, VnNoteRuleService.Outcome(-0.10m));
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Outcome(0.049m));
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Outcome(-0.039m));
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Outcome(0m));
    }

    [Fact]
    public void Rule_needs_trend_and_macd_to_agree_and_vetoes_extreme_rsi()
    {
        // Both reads agree → directional. A move beyond 1% and a positive histogram are enough.
        Assert.Equal(NoteDirection.Up, VnNoteRuleService.Rule(60, 0.5m, 101.5m, 100m));
        Assert.Equal(NoteDirection.Down, VnNoteRuleService.Rule(40, -0.5m, 98.5m, 100m));
        // Exactly 1% is not beyond the threshold, so the trend read abstains.
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(60, 0.5m, 101m, 100m));
        // Either read abstaining or disagreeing → Sideways.
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(60, 0.5m, 100.5m, 100m)); // move < 1%
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(60, -0.5m, 103m, 100m)); // MACD disagrees
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(60, 0m, 103m, 100m));     // flat MACD
        // An extreme RSI vetoes a directional note.
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(75, 0.5m, 103m, 100m));
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(25, -0.5m, 97m, 100m));
        // Just inside the limit the note stands.
        Assert.Equal(NoteDirection.Up, VnNoteRuleService.Rule(74.99m, 0.5m, 103m, 100m));
        Assert.Equal(NoteDirection.Down, VnNoteRuleService.Rule(25.01m, -0.5m, 97m, 100m));
        Assert.Equal(NoteDirection.Sideways, VnNoteRuleService.Rule(60, 0.5m, 103, 0));
    }

    [Fact]
    public void Build_scores_the_target_20_bars_later_and_lists_newest_first()
    {
        // 22 warm-up bars, then a signal bar at 100; the bar 20 later is 110 (Up); the rest never reaches a target.
        var closes = Enumerable.Repeat(100m, 22).ToList();
        closes.Add(100m);                                   // index 22: signal date
        closes.AddRange(Enumerable.Repeat(100m, H - 1));    // indices 23..41
        closes.Add(110m);                                   // index 42: target, +10% → Up
        closes.AddRange(Enumerable.Repeat(100m, 3));        // pending notes

        var notes = VnNoteRuleService.Build(Bars([.. closes]));

        // Signal dates are every bar from index 21 (warm-up) on: 25 notes, newest first.
        Assert.Equal(25, notes.Count);
        Assert.True(notes[0].SignalDate > notes[^1].SignalDate);
        // Only the signals at index 21..25 have their target bar (21+20=41 … 25+20=45) inside the data.
        var scored = notes.Where(n => n.Hit.HasValue).OrderBy(n => n.SignalDate).ToList();
        Assert.Equal(5, scored.Count);
        Assert.Equal(20, notes.Count(n => n.Hit is null));
        // Index 21: flat → rule Sideways, target flat → Sideways, a hit at 0%.
        Assert.True(scored[0].Hit);
        Assert.Equal(0m, scored[0].ReturnPct!.Value);
        var first = scored[1];
        Assert.Equal(new DateTime(2026, 1, 1).AddDays(22), first.SignalDate);
        Assert.Equal(new DateTime(2026, 1, 1).AddDays(42), first.TargetDate);
        Assert.Equal(0.10m, first.ReturnPct!.Value, 6);
        // The rule said Sideways here (flat 20-session change), and Up happened, so the note is wrong.
        Assert.Equal(NoteDirection.Sideways, first.Direction);
        Assert.False(first.Hit);
    }

    [Fact]
    public void Score_counts_hits_baseline_and_non_overlapping_notes()
    {
        // Six scored notes, 40 calendar days apart, so their windows never overlap. Returns: Up, Up, Sideways,
        // Sideways, Sideways, Down; the rule said Sideways each time.
        var notes = new List<VnNote>();
        for (var i = 0; i < 6; i++)
        {
            var signal = new DateTime(2026, 1, 1).AddDays(i * 40);
            var r = i switch { 0 or 1 => 0.08m, 5 => -0.10m, _ => 0.01m };
            notes.Add(new VnNote(signal, NoteDirection.Sideways, signal.AddDays(20), r, r is > -0.04m and < 0.05m));
        }
        notes.Reverse();

        var score = VnNoteRuleService.Score(notes, hist: []);

        Assert.Equal(6, score.Scored);
        Assert.Equal(3, score.Hits);
        // With no candle history every baseline is the no-history default, Sideways, which matches notes 2, 3 and 4.
        Assert.Equal(3, score.BaselineHits);
        Assert.Equal(6, score.NonOverlapping);
        Assert.False(score.EnoughSample);
    }

    [Fact]
    public void Baseline_counts_every_20_session_outcome_of_the_history_before_the_signal()
    {
        // A rising history: every 20-session outcome is Up. The one note is Down, and its baseline is Up.
        var hist = Bars([.. Enumerable.Range(0, 60).Select(i => 100m + i)]);
        var closes = hist.Select(d => d.Close).ToArray();
        var sig = 30;
        var r = -0.10m;
        var note = new VnNote(hist[sig].Date, NoteDirection.Down, hist[sig + H].Date, r, true);

        var score = VnNoteRuleService.Score([note], hist);

        Assert.Equal(1, score.Scored);
        Assert.Equal(1, score.Hits);
        // The baseline for signal 30 counts outcomes of signals 0..29 (all Up), so it is Up and misses the Down note.
        Assert.Equal(0, score.BaselineHits);
        Assert.Equal(1, score.NonOverlapping);
    }
}
