using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;

namespace BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;

/// <summary>One row of the VN30 strength board; a `null` number is unknown, never zero.</summary>
public sealed record VnStrengthRow(
    string Symbol,
    decimal? Close,
    decimal? R3m,
    decimal? R6m,
    decimal? R12m,
    decimal? Ex3m,
    decimal? Ex6m,
    decimal? Ex12m,
    int? Rank,
    bool Top,
    /// <summary>The rule's latest 20-session note and its whole-journal score; null when the symbol has no history yet.</summary>
    VnNote? LatestNote,
    VnNoteScore? Score);

public sealed record VnStrengthBoard(
    DateTime? Session,
    IReadOnlyList<VnStrengthRow> Rows,
    IReadOnlyList<string> Missing,
    IReadOnlyList<decimal?> IndexReturns);

/// <summary>
/// Ranks a fixed basket by 3/6/12-month return and the excess over VNINDEX, on the adjusted closes that
/// IVnMarketClient already returns, so no exporter or static data set is needed. Each symbol's 20-session note
/// journal is built from the same candles in the same pass.
/// ponytail: the basket is a hard-coded VN30 list; upgrade to the review basket in data when one exists.
/// </summary>
public sealed class VnStrengthService
{
    public const int RankingMonths = 6;
    public const int TopK = 10;
    /// <summary>About 21 trading sessions a month; the reference close is the last one at or before it.</summary>
    public const int SessionsPerMonth = 21;
    // Ranking needs 12*21+5 = 257 bars; the note journal built from the same candles wants VnNoteRuleService.HistoryBars
    // (300, the larger), so that the board's score equals the journal tab's score for the same symbol.
    private const int Bars = VnNoteRuleService.HistoryBars;
    private const int Parallel = 6;

    /// <summary>Current VN30 constituents (wwwroot/trading/vndesk/lists.json).</summary>
    public static readonly string[] Basket =
        ["ACB", "BCM", "BID", "BVH", "CTG", "FPT", "GAS", "GVR", "HDB", "HPG", "LPB", "MBB", "MSN", "MWG", "PLX", "PNJ", "POW", "SAB", "SHB", "SSB", "SSI", "STB", "TCB", "TPB", "VCB", "VHM", "VIB", "VIC", "VNM", "VPB"];

    public async Task<VnStrengthBoard> BuildAsync(
        IVnMarketClient market, IReadOnlyList<string>? basket = null, CancellationToken ct = default)
    {
        var symbols = basket ?? Basket;
        var index = await market.GetMarketIndexHistoryAsync("VNINDEX", Bars, ct);
        var indexReturns = Returns(index);
        var histories = new Dictionary<string, List<StockData>>(StringComparer.OrdinalIgnoreCase);
        var missing = new List<string>();
        // The board needs whole histories, so the quotes of GetLatestManyAsync do not fit: fetch in parallel here.
        using var sem = new SemaphoreSlim(Parallel);
        var loads = symbols.Select(async symbol =>
        {
            await sem.WaitAsync(ct);
            try
            {
                var hist = await market.GetHistoricalAsync(symbol, Bars, ct: ct);
                lock (histories) histories[symbol] = hist;
            }
            finally { sem.Release(); }
        });
        await Task.WhenAll(loads);

        var rows = new List<VnStrengthRow>();
        DateTime? session = index.Count > 0 ? index[^1].Date : null;
        foreach (var symbol in symbols)
        {
            var hist = histories[symbol];
            if (hist.Count == 0) { missing.Add(symbol); continue; }
            if (session is null || hist[^1].Date > session) session = hist[^1].Date;
            var r = Returns(hist);
            // A journal needs warm-up plus a horizon; shorter histories still rank, with no note columns.
            var notes = VnNoteRuleService.Build(hist);
            var latest = notes.Count > 0 ? notes[0] : null;
            rows.Add(new VnStrengthRow(
                symbol, hist[^1].Close, r[0], r[1], r[2],
                Excess(r[0], indexReturns[0]), Excess(r[1], indexReturns[1]), Excess(r[2], indexReturns[2]),
                null, false, latest, latest is null ? null : VnNoteRuleService.Score(notes, hist)));
        }

        var ranked = rows.Where(x => x.R6m.HasValue).OrderByDescending(x => x.R6m).ToList();
        for (var i = 0; i < ranked.Count; i++)
            ranked[i] = ranked[i] with { Rank = i + 1, Top = i < TopK };

        return new VnStrengthBoard(session, [.. ranked, .. rows.Where(x => !x.R6m.HasValue)], missing, indexReturns);
    }

    /// <summary>3/6/12-month returns as fractions, each from the close 3/6/12 months before the last bar.</summary>
    internal static decimal?[] Returns(List<StockData> hist)
    {
        if (hist.Count == 0) return [null, null, null];
        var last = hist[^1].Close;
        var r = new decimal?[3];
        for (var m = 0; m < 3; m++)
        {
            var bars = (m + 1) * SessionsPerMonth;
            if (hist.Count < bars + 1 || last <= 0) continue;
            // The reference bar is `bars` sessions before the last one.
            var refClose = hist[Math.Max(0, hist.Count - 1 - bars)].Close;
            if (refClose > 0) r[m] = last / refClose - 1;
        }
        return r;
    }

    private static decimal? Excess(decimal? r, decimal? i) => r is not null && i is not null ? r - i : null;
}
