using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

/// <summary>
/// KeyLocalizer returns the key itself, so the output is the key VnText picked.
/// ponytail: argument extraction is covered only through which key matches; add a
/// formatting localizer if a rule's placeholders get re-ordered.
/// </summary>
public class VnTextTests
{
    private readonly KeyLocalizer _L = new();

    [Theory]
    // exact source strings produced by TradeScoreService, OrderBlockDetector, MoneyFlowCalculator, MoneyFlowScanService
    [InlineData("Trend: 10/10", "Trading_TS_Trend")]
    [InlineData("MA stack: 8/8", "Trading_TS_MaStack")]
    [InlineData("RSI 62.3: 6/6", "Trading_TS_Rsi")]
    [InlineData("MACD hist: 5/5", "Trading_TS_Macd")]
    [InlineData("Vol xTB 1.4: 2/6", "Trading_TS_Vol")]
    [InlineData("Không có dữ liệu cơ bản", "Trading_Score_NoFundamentals")]
    [InlineData("Không có dữ liệu thị trường", "Trading_Score_NoMarket")]
    [InlineData("VN-Index trend: 8/10", "Trading_Score_VnIndexTrend")]
    [InlineData("Ngành Ngân hàng RS +2.5%: 8/10", "Trading_Score_SectorRsNote")]
    [InlineData("ATR% 1.2: 4/4", "Trading_TS_Atr")]
    [InlineData("Thanh khoản TB20: 2/3", "Trading_Score_Liq")]
    [InlineData("Khoảng cách SL 4.3%: 3/3", "Trading_Score_Stop")]
    [InlineData("TCBS cung cầu 1.25, NN ròng 120000: +1", "Trading_Score_TcbsFlow")]
    [InlineData("Râu trên dài — short", "Trading_OB_TopPin")]
    [InlineData("Inside bar bearish — short", "Trading_OB_TopInside")]
    [InlineData("Râu dưới dài — long", "Trading_OB_BotPin")]
    [InlineData("Inside bar bullish — long", "Trading_OB_BotInside")]
    [InlineData("SLong 2.10 > 1.5", "Trading_Flow_SLongAbove")]
    [InlineData("SLong 2.10 > 1.00 (10 phiên trước)", "Trading_Flow_SLongRising")]
    [InlineData("Thiếu lịch sử", "Trading_Flow_NoHistory")]
    [InlineData("Score 1.20 > 0", "Trading_Flow_ScorePositive")]
    [InlineData("Maker -0.50 > -1", "Trading_Flow_MakerAbove")]
    [InlineData("Close 125.00 > SMA20 120.00", "Trading_Flow_CloseAbove")]
    // negative and decimal values from the calculators
    [InlineData("Ngành Ngân hàng RS -2.5%: 8/10", "Trading_Score_SectorRsNote")]
    [InlineData("Khoảng cách SL 4.3%: 3/3", "Trading_Score_Stop")]
    [InlineData("TCBS cung cầu 1.25, NN ròng -120000: -1", "Trading_Score_TcbsFlow")]
    [InlineData("Score -0.30 > 0", "Trading_Flow_ScorePositive")]
    [InlineData("Cung cầu 1.20 · NN 500", "Trading_Flow_SupplyDemand")]
    public void MatchesCalculatorOutput(string input, string expectedKey) =>
        Assert.Equal(expectedKey, VnText.T(_L, input));

    [Theory]
    [InlineData("")]
    [InlineData("P/E 12.5: 8/10")]
    [InlineData("tên ngành bất kỳ")]
    public void UnknownTextIsReturnedUnchanged(string input) =>
        Assert.Equal(input, VnText.T(_L, input));
}
