using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Resources;
using Microsoft.Extensions.Localization;

namespace BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;

/// <summary>
/// Localises text produced by the static VnDesk calculators (trade-score notes, order-block
/// notes, money-flow conditions). Those calculators are static and mirrored in StockPrj, so they
/// stay untouched; the UI passes their output here.
/// ponytail: matches the Vietnamese source text by regex. If a format changes in the calculator,
/// the text falls back to Vietnamese — extend the table here.
/// </summary>
public static partial class VnText
{
    private readonly record struct Rule(Regex Pattern, string Key, int ArgCount);

    private static Rule R(string pattern, string key, int args) => new(new Regex(pattern, RegexOptions.CultureInvariant), key, args);

    private static readonly Rule[] Rules =
    [
        // Trade-score notes
        R(@"^Trend: (\d+)/10$", "Trading_TS_Trend", 1),
        R(@"^MA stack: (\d+)/8$", "Trading_TS_MaStack", 1),
        R(@"^RSI .*: (\d+)/6$", "Trading_TS_Rsi", 1),
        R(@"^MACD hist: (\d+)/5$", "Trading_TS_Macd", 1),
        R(@"^Vol xTB .*: (\d+)/6$", "Trading_TS_Vol", 1),
        R(@"^Không có dữ liệu cơ bản$", "Trading_Score_NoFundamentals", 0),
        R(@"^Không có dữ liệu thị trường$", "Trading_Score_NoMarket", 0),
        R(@"^VN-Index trend: (\d+)/10$", "Trading_Score_VnIndexTrend", 1),
        R(@"^Ngành (.*) RS ([+-]?[\d.]+)%: (\d+)/10$", "Trading_Score_SectorRsNote", 3),
        R(@"^ATR% .*: (\d+)/4$", "Trading_TS_Atr", 1),
        R(@"^Thanh khoản TB20: (\d+)/3$", "Trading_Score_Liq", 1),
        R(@"^Khoảng cách SL ([+-]?[\d.]+)%: (\d+)/3$", "Trading_Score_Stop", 2),
        R(@"^TCBS cung cầu (.*), NN ròng (.*): ([+-]?\d+)$", "Trading_Score_TcbsFlow", 3),

        // Order-block notes
        R(@"^Râu trên dài — short$", "Trading_OB_TopPin", 0),
        R(@"^Inside bar bearish — short$", "Trading_OB_TopInside", 0),
        R(@"^Râu dưới dài — long$", "Trading_OB_BotPin", 0),
        R(@"^Inside bar bullish — long$", "Trading_OB_BotInside", 0),

        // Money-flow conditions and notes
        R(@"^SLong ([\d.]+) > 1\.5$", "Trading_Flow_SLongAbove", 1),
        R(@"^SLong (.*) > (.*) \(10 phiên trước\)$", "Trading_Flow_SLongRising", 2),
        R(@"^Thiếu lịch sử$", "Trading_Flow_NoHistory", 0),
        R(@"^Score ([+-]?[\d.]+) > 0$", "Trading_Flow_ScorePositive", 1),
        R(@"^Maker ([+-]?[\d.]+) > -1$", "Trading_Flow_MakerAbove", 1),
        R(@"^Close (.*) > SMA20 (.*)$", "Trading_Flow_CloseAbove", 2),
        R(@"^Cung cầu (.*) · NN (.*)$", "Trading_Flow_SupplyDemand", 2),
    ];

    /// <summary>Returns the localised text, or the input unchanged when no rule matches.</summary>
    public static string T(IStringLocalizer<SharedResources> L, string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        foreach (var r in Rules)
        {
            var m = r.Pattern.Match(text);
            if (!m.Success) continue;
            var args = new object[r.ArgCount];
            for (var i = 0; i < r.ArgCount; i++) args[i] = m.Groups[i + 1].Value;
            try { return L[r.Key, args].Value; }
            catch (FormatException) { return text; } // rule and resource placeholders disagree; show the source text rather than crash the page
        }

        return text;
    }
}
