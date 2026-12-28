using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;

namespace BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;

public enum NoteDirection { Up, Down, Sideways }

/// <summary>One rule-based note: the direction the fixed rule gave on SignalDate, and how it scored 20 sessions later.</summary>
public sealed record VnNote(DateTime SignalDate, NoteDirection Direction, DateTime? TargetDate, decimal? ReturnPct, bool? Hit);

public sealed record VnNoteScore(int Scored, int Hits, int BaselineHits, int NonOverlapping)
{
    /// <summary>"mẫu nhỏ" below 30 non-overlapping scored notes, the minimum of the direction-score-v1 rule.</summary>
    public const int MinSample = 30;
    public bool EnoughSample => NonOverlapping >= MinSample;
}

/// <summary>
/// Rebuilds a 20-session note journal from the adjusted closes IVnMarketClient already returns. The rule reads only
/// candles up to the signal date, so a note computed today for an old date is the one the rule would have given then;
/// nothing is stored. Scoring follows direction-score-v1: target bar = 20 sessions later; R >= +5% is Up,
/// R <= -4% is Down, else Sideways; the baseline is the most frequent outcome of the symbol's own history up to the
/// signal date (tie: Sideways, Up, Down; no history: Sideways).
/// ponytail: the symbol's own candles are the trading calendar (no HOSE holiday table), so a missing bar shifts the
/// target by one. Upgrade to a holiday calendar when one exists.
/// </summary>
public sealed class VnNoteRuleService
{
    public const int Horizon = 20;
    /// <summary>About 260 sessions a year: enough for a year of notes plus warm-up.</summary>
    public const int HistoryBars = 300;
    /// <summary>The page lists at most this many notes, newest first; the score counts all of them.</summary>
    public const int NoteLimit = 60;
    public const decimal UpThreshold = 0.05m;
    public const decimal DownThreshold = -0.04m;
    /// <summary>RSI(14) and the 20-session change need this many closes before the first note.</summary>
    public const int Warmup = 21;

    /// <summary>All notes, newest first.</summary>
    public static IReadOnlyList<VnNote> Build(IReadOnlyList<StockData> hist)
    {
        var closes = hist.Select(d => d.Close).ToArray();
        if (closes.Length < Warmup + 1) return [];
        var rsi = Rsi(closes, 14);
        var macd = MacdHistogram(closes, 12, 26, 9);
        var notes = new List<VnNote>(closes.Length);
        for (var i = Warmup; i < closes.Length; i++)
        {
            var dir = Rule(rsi[i], macd[i], closes[i], closes[i - 20]);
            var target = i + Horizon;
            if (target >= closes.Length || closes[i] <= 0)
            {
                notes.Add(new VnNote(hist[i].Date, dir, null, null, null));
                continue;
            }
            var r = closes[target] / closes[i] - 1;
            notes.Add(new VnNote(hist[i].Date, dir, hist[target].Date, r, dir == Outcome(r)));
        }
        notes.Reverse();
        return notes;
    }

    /// <summary>
    /// The rule, on data known at the signal date. Two independent reads each add a point: the 20-session change
    /// (beyond ±1%) and the MACD histogram's sign. A note needs both to agree (score ±2); RSI(14) at 75 or more, or
    /// 25 or less, vetoes a directional note, since a move that is already extreme tends not to persist.
    /// ponytail: thresholds are fixed, chosen by reasoning, not fitted on data; fit them on a training set and test
    /// out-of-sample before trusting a change.
    /// </summary>
    public static NoteDirection Rule(decimal rsi, decimal macdHist, decimal close, decimal close20Ago)
    {
        if (close20Ago <= 0) return NoteDirection.Sideways;
        var change = close / close20Ago - 1;
        var score = (change > TrendThreshold ? 1 : change < -TrendThreshold ? -1 : 0)
                  + (macdHist > 0 ? 1 : macdHist < 0 ? -1 : 0);
        if (score == 2 && rsi < ExtremeRsi) return NoteDirection.Up;
        if (score == -2 && rsi > 100 - ExtremeRsi) return NoteDirection.Down;
        return NoteDirection.Sideways;
    }

    /// <summary>The 20-session change beyond which the trend read votes, as a fraction.</summary>
    public const decimal TrendThreshold = 0.01m;
    /// <summary>RSI(14) from which a directional note is vetoed as already extreme (75 and up, or 25 and down).</summary>
    public const decimal ExtremeRsi = 75m;

    /// <summary>What a return counts as: +5% or more is Up, -4% or less is Down, else Sideways.</summary>
    public static NoteDirection Outcome(decimal r) =>
        r >= UpThreshold ? NoteDirection.Up : r <= DownThreshold ? NoteDirection.Down : NoteDirection.Sideways;

    /// <summary>Score over the scored notes: hits, the baseline's hits on the same notes, non-overlapping count.</summary>
    public static VnNoteScore Score(IReadOnlyList<VnNote> newestFirst, IReadOnlyList<StockData> hist)
    {
        // Every 20-session outcome of the symbol's history, in date order: the baseline is its mode before a signal.
        var outcomes = new List<(DateTime SignalDate, NoteDirection Outcome)>(hist.Count);
        var closes = hist.Select(d => d.Close).ToArray();
        for (var i = 0; i + Horizon < closes.Length; i++)
            if (closes[i] > 0) outcomes.Add((hist[i].Date, Outcome(closes[i + Horizon] / closes[i] - 1)));

        var scored = newestFirst.Where(n => n.Hit.HasValue).OrderBy(n => n.SignalDate).ToList();
        int hits = 0, baseline = 0, independent = 0;
        var next = 0; // outcomes are date-ascending, as are the scored notes
        var counts = (Up: 0, Down: 0, Side: 0);
        var lastKeptTarget = DateTime.MinValue;
        foreach (var n in scored)
        {
            if (n.Hit == true) hits++;
            while (next < outcomes.Count && outcomes[next].SignalDate < n.SignalDate)
            {
                var o = outcomes[next++].Outcome;
                if (o == NoteDirection.Up) counts.Up++; else if (o == NoteDirection.Down) counts.Down++; else counts.Side++;
            }
            // Tie order: Sideways, Up, then Down; no history → Sideways.
            var b = counts.Side >= counts.Up && counts.Side >= counts.Down ? NoteDirection.Sideways
                : counts.Up >= counts.Down ? NoteDirection.Up : NoteDirection.Down;
            if (b == Actual(n)) baseline++;
            // A note whose window starts after the last kept one's ends does not overlap it.
            if (n.SignalDate > lastKeptTarget)
            {
                independent++;
                lastKeptTarget = n.TargetDate!.Value;
            }
        }
        return new VnNoteScore(scored.Count, hits, baseline, independent);
    }

    public static NoteDirection Actual(VnNote n) => Outcome(n.ReturnPct!.Value);

    // Wilder RSI(14): running average gain/loss over the whole series, 50 where undefined.
    private static decimal[] Rsi(decimal[] closes, int period)
    {
        var rsi = new decimal[closes.Length];
        if (closes.Length <= period) return rsi;
        decimal gain = 0, loss = 0;
        for (var i = 1; i <= period; i++) AddChange(closes[i] - closes[i - 1], ref gain, ref loss);
        rsi[period] = RsiValue(gain, loss);
        for (var i = period + 1; i < closes.Length; i++)
        {
            gain = (gain * (period - 1) + Math.Max(0, closes[i] - closes[i - 1])) / period;
            loss = (loss * (period - 1) + Math.Max(0, closes[i - 1] - closes[i])) / period;
            rsi[i] = RsiValue(gain, loss);
        }
        return rsi;
    }

    private static void AddChange(decimal d, ref decimal gain, ref decimal loss)
    {
        if (d > 0) gain += d; else loss -= d;
    }

    private static decimal RsiValue(decimal gain, decimal loss) =>
        gain + loss == 0 ? 50 : Math.Round(100m * gain / (gain + loss), 2);

    private static decimal[] MacdHistogram(decimal[] closes, int fast, int slow, int signal)
    {
        var fastEma = Ema(closes, fast);
        var slowEma = Ema(closes, slow);
        var macd = new decimal[closes.Length];
        for (var i = 0; i < closes.Length; i++) macd[i] = fastEma[i] - slowEma[i];
        var sig = Ema(macd, signal);
        var hist = new decimal[closes.Length];
        for (var i = 0; i < closes.Length; i++) hist[i] = macd[i] - sig[i];
        return hist;
    }

    private static decimal[] Ema(decimal[] values, int period)
    {
        var ema = new decimal[values.Length];
        if (values.Length < period) return ema;
        decimal sum = 0;
        for (var i = 0; i < period; i++) sum += values[i];
        ema[period - 1] = sum / period;
        var k = 2m / (period + 1);
        for (var i = period; i < values.Length; i++) ema[i] = (values[i] - ema[i - 1]) * k + ema[i - 1];
        return ema;
    }
}
