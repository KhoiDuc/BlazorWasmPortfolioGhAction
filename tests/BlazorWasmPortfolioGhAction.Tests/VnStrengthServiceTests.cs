using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;
using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class VnStrengthServiceTests
{
    private const int M = VnStrengthService.SessionsPerMonth;

    /// <summary>Closes grow by `pct` each bar, so a 6-month return is known and ordered.</summary>
    private static List<StockData> Series(string symbol, decimal pct, int bars) => Enumerable.Range(0, bars)
        .Select(i => new StockData
        {
            Symbol = symbol,
            Date = new DateTime(2026, 1, 1).AddDays(i),
            Close = 100m * (decimal)Math.Pow(1 + (double)pct, i),
            Open = 100m, High = 200m, Low = 50m,
        }).ToList();

    private sealed class FakeMarket : IVnMarketClient
    {
        public Dictionary<string, List<StockData>> Data { get; } = [];
        public string? LastError => null;
        public void ClearCache() { }
        public Task<List<MarketIndex>> FetchIndicesAsync(CancellationToken ct = default) => Task.FromResult(new List<MarketIndex>());
        public Task<List<string>> FetchSymbolsAsync(CancellationToken ct = default) => Task.FromResult(new List<string>());
        public Task<List<StockData>> GetLatestManyAsync(IReadOnlyList<string> symbols, IProgress<int>? progress = null, int maxParallel = 12, CancellationToken ct = default, bool forceRefresh = false) => Task.FromResult(new List<StockData>());
        public Task<List<IntradayData>> FetchIntradayAsync(string symbol, CancellationToken ct = default) => Task.FromResult(new List<IntradayData>());
        public Task<List<StockData>> GetHistoricalAsync(string symbol, int sessions = 250, string timeframe = "daily", CancellationToken ct = default, bool forceRefresh = false) =>
            Task.FromResult(Data.GetValueOrDefault(symbol) ?? []);
        public Task<List<StockData>> GetMarketIndexHistoryAsync(string indexCode = "VNINDEX", int sessions = 250, CancellationToken ct = default) =>
            Task.FromResult(Data.GetValueOrDefault(indexCode) ?? []);
    }

    [Fact]
    public async Task Ranks_by_6m_return_marks_top_and_excess_over_index()
    {
        var market = new FakeMarket();
        market.Data["VNINDEX"] = Series("VNINDEX", 0.001m, 12 * M + 1);
        // 12 ranked symbols with different growth, plus one too short for 6 months.
        var basket = Enumerable.Range(0, 12).Select(i => $"S{i:D2}").ToList();
        for (var i = 0; i < 12; i++)
            market.Data[basket[i]] = Series(basket[i], 0.0005m * (i + 1), 12 * M + 1);
        market.Data["SHORT"] = Series("SHORT", 0.01m, 10);
        basket.Add("SHORT");

        var board = await new VnStrengthService().BuildAsync(market, basket);

        Assert.Empty(board.Missing);
        Assert.Equal(13, board.Rows.Count);
        var best = board.Rows[0];
        Assert.Equal("S11", best.Symbol);
        Assert.Equal(1, best.Rank);
        Assert.True(best.Top);
        Assert.Equal(11, board.Rows[10].Rank);
        Assert.False(board.Rows[10].Top);
        // Excess = symbol return minus index return over the same 6 months.
        Assert.Equal(best.R6m!.Value - board.IndexReturns[1]!.Value, best.Ex6m!.Value, 6);
        // A series too short for 6 months is unranked, listed last, and its returns stay null (never 0).
        var shortRow = board.Rows[^1];
        Assert.Equal("SHORT", shortRow.Symbol);
        Assert.Null(shortRow.Rank);
        Assert.Null(shortRow.R6m);
    }

    [Fact]
    public void Return_uses_the_close_n_sessions_before_the_last_bar()
    {
        var hist = Series("X", 0m, 2 * M + 1); // flat
        hist[^1].Close = 110m;
        var r = VnStrengthService.Returns(hist);
        Assert.Equal(0.10m, r[1]!.Value, 2);
        Assert.Null(r[2]); // not enough bars for 12 months
    }
}
