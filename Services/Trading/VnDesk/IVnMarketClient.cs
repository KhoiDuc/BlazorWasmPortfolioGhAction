using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;

namespace BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;

public interface IVnMarketClient
{
    Task<List<MarketIndex>> FetchIndicesAsync(CancellationToken ct = default);
    Task<List<string>> FetchSymbolsAsync(CancellationToken ct = default);
    Task<List<StockData>> GetHistoricalAsync(string symbol, int sessions = 250, string timeframe = "daily", CancellationToken ct = default, bool forceRefresh = false);
    Task<List<StockData>> GetLatestManyAsync(IReadOnlyList<string> symbols, IProgress<int>? progress = null, int maxParallel = 12, CancellationToken ct = default, bool forceRefresh = false);
    Task<List<IntradayData>> FetchIntradayAsync(string symbol, CancellationToken ct = default);
    Task<List<StockData>> GetMarketIndexHistoryAsync(string indexCode = "VNINDEX", int sessions = 250, CancellationToken ct = default);
    void ClearCache();
    string? LastError { get; }
}
