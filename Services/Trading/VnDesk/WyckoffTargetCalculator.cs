using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;

namespace BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;

public enum WyckoffStatus { Watch, TestingBottom, NearBottomLowVolume, NearBottom, AboveMa20, FailedRebound, Sideways, FastDrop }

public sealed record WyckoffTargetRow(
    string Symbol, decimal Price, decimal ZoneLow, decimal ZoneHigh,
    decimal? PfTarget, decimal? HeightTarget, bool PfHit, bool HeightHit,
    decimal Bottom, DateTime BottomDate, int HeldSessions,
    WyckoffStatus Status, decimal? ReboundHigh);

public static class WyckoffTargetCalculator
{
    public const int ZoneHalfWidth = 30;
    public const int WatchSessions = 20;
    private const decimal BoxPct = 0.01m;
    private const int Reversal = 3;
    private const decimal TooFar = 0.4m;

    // ponytail: zone = ±30 bars around the highest high; P&F uses closes with a 1%-of-zone-low box, not the broker's box table. Tune if targets drift from the source.
    public static WyckoffTargetRow? Compute(string symbol, List<StockData> history)
    {
        var d = Adjust(history.OrderBy(x => x.Date).ToList());
        if (d.Count < 2 * ZoneHalfWidth) return null;

        var peak = 0;
        for (var i = 1; i < d.Count; i++) if (d[i].High >= d[peak].High) peak = i;

        var from = Math.Max(0, peak - ZoneHalfWidth);
        var to = Math.Min(d.Count - 1, peak + ZoneHalfWidth);
        if (to >= d.Count - 1) return null;

        var zone = d.GetRange(from, to - from + 1);
        var high = zone.Max(x => x.High);
        var low = zone.Min(x => x.Low);
        if (low <= 0) return null;

        var height = low - (high - low);
        decimal? heightTarget = height >= low * TooFar ? height : null;
        var pf = low - PfColumns(zone.Select(x => x.Close).ToList(), low * BoxPct) * low * BoxPct * Reversal;
        decimal? pfTarget = pf >= low * TooFar ? pf : null;

        var bottom = to + 1;
        for (var i = to + 2; i < d.Count; i++) if (d[i].Low <= d[bottom].Low) bottom = i;
        var bLow = d[bottom].Low;
        var pfHit = pfTarget is not null && bLow <= pfTarget;
        var heightHit = heightTarget is not null && bLow <= heightTarget;
        if (!pfHit && !heightHit) return null;

        var held = d.Count - 1 - bottom;
        var (status, rebound) = Classify(d, bottom, low);
        return new WyckoffTargetRow(symbol, d[^1].Close, low, high, pfTarget, heightTarget, pfHit, heightHit,
            bLow, d[bottom].Date, held, status, rebound);
    }

    // ponytail: raw closes are unadjusted; a close-to-close jump beyond the ±7% exchange limit (here 15%/18%) is a split/bonus-share event, so older bars are rescaled by that jump. Swap for the API's adjusted prices if exact dividends matter.
    private static List<StockData> Adjust(List<StockData> d)
    {
        var res = new List<StockData>(d.Count);
        var factor = 1m;
        for (var i = d.Count - 1; i >= 0; i--)
        {
            var x = d[i];
            res.Add(factor == 1m ? x : new StockData
            {
                Symbol = x.Symbol, Date = x.Date, Volume = x.Volume,
                Open = x.Open * factor, High = x.High * factor, Low = x.Low * factor, Close = x.Close * factor,
            });
            if (i > 0 && d[i - 1].Close > 0)
            {
                var jump = d[i].Close / d[i - 1].Close;
                if (jump < 0.85m || jump > 1.18m) factor *= jump;
            }
        }
        res.Reverse();
        return res;
    }

    private static int PfColumns(List<decimal> closes, decimal box)
    {
        if (closes.Count == 0 || box <= 0) return 1;
        var cols = 1;
        var dir = 0;
        var ext = closes[0];
        foreach (var c in closes.Skip(1))
        {
            if (dir == 0)
            {
                if (Math.Abs(c - ext) >= box) { dir = c > ext ? 1 : -1; ext = c; }
            }
            else if (dir * (c - ext) > 0) ext = c;
            else if (dir * (ext - c) >= Reversal * box) { cols++; dir = -dir; ext = c; }
        }
        return cols;
    }

    private static (WyckoffStatus, decimal?) Classify(List<StockData> d, int bottom, decimal zoneLow)
    {
        var last = d[^1];
        var bLow = d[bottom].Low;
        if (bLow <= zoneLow * 0.5m) return (WyckoffStatus.FastDrop, null);

        var reboundHigh = d.Skip(bottom).Max(x => x.High);
        if (reboundHigh >= bLow * 1.1m && last.Close <= reboundHigh * 0.9m) return (WyckoffStatus.FailedRebound, reboundHigh);

        if (d.Count >= 20 && last.Close > d.TakeLast(20).Average(x => x.Close)) return (WyckoffStatus.AboveMa20, null);

        if (last.Close <= bLow * 1.03m)
        {
            var recent = d.TakeLast(5).Average(x => x.Volume);
            var prior = d.Skip(Math.Max(0, d.Count - 25)).Take(20).Average(x => x.Volume);
            return (recent < prior ? WyckoffStatus.NearBottomLowVolume : WyckoffStatus.NearBottom, null);
        }

        var tail = d.TakeLast(10).ToList();
        if (tail.Count == 10 && (tail.Max(x => x.High) - tail.Min(x => x.Low)) / last.Close < 0.06m) return (WyckoffStatus.Sideways, null);

        return d.Count > 5 && last.Close < d[^6].Close ? (WyckoffStatus.TestingBottom, null) : (WyckoffStatus.Watch, null);
    }
}
