using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Services.Trading;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class BrokerDeskModelsTests
{
    [Fact]
    public void ComputePerformance_does_not_double_count_multi_sell_position()
    {
        var portfolio = new BrokerPortfolio
        {
            ClosedPositions =
            [
                new BrokerPosition
                {
                    Symbol = "VNM",
                    Buys = [new BrokerLot { Id = "b1", BoughtAt = new DateTime(2026, 1, 5), Price = 60m, Quantity = 1000m }],
                    Sells =
                    [
                        new BrokerSell { Id = "s1", SoldAt = new DateTime(2026, 2, 10), Price = 65m, Quantity = 500m, Fee = 10_000m, Tax = 5_000m },
                        new BrokerSell { Id = "s2", SoldAt = new DateTime(2026, 3, 12), Price = 70m, Quantity = 500m, Fee = 10_000m, Tax = 5_000m },
                    ]
                }
            ]
        };

        var report = BrokerPortfolioStatsCalculator.ComputePerformance(portfolio);

        // s1: (65 - 60) * 500 * 1000 - 15,000 = 2,485,000
        // s2: (70 - 60) * 500 * 1000 - 15,000 = 4,985,000
        // Total = 7,470,000 (previously was 2 * 7,470,000)
        Assert.Equal(2, report.TotalTrades);
        Assert.Equal(7_470_000m, report.TotalRealized);
        Assert.Equal(4_985_000m, report.Months[0].Realized);
        Assert.Equal(2_485_000m, report.Months[1].Realized);
    }

    [Fact]
    public void RealizedPnl_uses_fifo_buy_fee_and_excludes_dividends()
    {
        var position = new BrokerPosition
        {
            Symbol = "FPT",
            Buys =
            [
                new BrokerLot { Id = "b1", BoughtAt = new DateTime(2026, 1, 1), Price = 50m, Quantity = 100m, Fee = 100m },
                new BrokerLot { Id = "b2", BoughtAt = new DateTime(2026, 1, 2), Price = 70m, Quantity = 100m }
            ],
            Sells = [new BrokerSell { Id = "s1", SoldAt = new DateTime(2026, 2, 1), Price = 80m, Quantity = 150m }],
            Dividends = [new BrokerDividend { Id = "d1", ExDate = new DateTime(2026, 3, 1), AmountPerShare = 1m, Quantity = 50 }]
        };

        Assert.Equal(3_499_900m, position.RealizedPnl);
        Assert.Equal(3_500_000m, position.RemainingCostBasis);
        Assert.Equal(50m, position.TotalDividends);
        Assert.Equal(3_499_900m / 8_500_100m * 100m, position.RealizedPnlPct);
    }

    [Fact]
    public void SectorBreakdown_computes_pct_against_vnd_cost_basis()
    {
        var portfolio = new BrokerPortfolio
        {
            Positions =
            [
                new BrokerPosition
                {
                    Symbol = "VNM",
                    Sector = "Consumer",
                    Buys = [new BrokerLot { Id = "b1", BoughtAt = new DateTime(2026, 1, 5), Price = 60m, Quantity = 1000m }],
                }
            ]
        };
        var quotes = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["VNM"] = 66m };

        var summary = BrokerPnlSummaryCalculator.Compute(portfolio, quotes);

        Assert.Single(summary.SectorBreakdown);
        Assert.Equal(6_000_000m, summary.SectorBreakdown[0].TotalPnl);
        Assert.Equal(10m, summary.SectorBreakdown[0].PnlPct);
    }

    [Fact]
    public void PortfolioStats_uses_remaining_cost_and_quantity_after_partial_sell()
    {
        var portfolio = new BrokerPortfolio
        {
            Positions =
            [
                new BrokerPosition
                {
                    Symbol = "FPT",
                    Buys = [new BrokerLot { Id = "b1", BoughtAt = new DateTime(2026, 1, 5), Price = 100m, Quantity = 1000m }],
                    Sells = [new BrokerSell { Id = "s1", SoldAt = new DateTime(2026, 2, 1), Price = 110m, Quantity = 400m }]
                }
            ]
        };
        var quotes = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase) { ["FPT"] = 120m };

        var stats = BrokerPortfolioStatsCalculator.Compute(portfolio, quotes);

        Assert.Equal(600m, stats.TotalQuantity);
        Assert.Equal(60_000_000m, stats.TotalCost);
        Assert.Equal(72_000_000m, stats.TotalMarketValue);
        Assert.Equal(12_000_000m, stats.TotalPnl);
        Assert.Equal(20m, stats.TotalPnlPct);
    }

    [Fact]
    public void SettlementCalendar_excludes_past_sells_and_dividends()
    {
        var now = new DateTime(2026, 6, 10, 10, 0, 0);
        var portfolio = new BrokerPortfolio
        {
            Positions =
            [
                new BrokerPosition
                {
                    Symbol = "HPG",
                    Buys = [new BrokerLot { Id = "b1", BoughtAt = new DateTime(2026, 5, 1), Price = 25m, Quantity = 1000m }],
                    Sells =
                    [
                        new BrokerSell { Id = "s-old", SoldAt = new DateTime(2026, 5, 10), Price = 28m, Quantity = 500m },
                        new BrokerSell { Id = "s-new", SoldAt = new DateTime(2026, 6, 9), Price = 29m, Quantity = 500m }
                    ],
                    Dividends =
                    [
                        new BrokerDividend { Id = "d-old", ExDate = new DateTime(2026, 5, 1), PayDate = new DateTime(2026, 5, 20), AmountPerShare = 1000m, Quantity = 1000 },
                        new BrokerDividend { Id = "d-new", ExDate = new DateTime(2026, 6, 1), PayDate = new DateTime(2026, 6, 20), AmountPerShare = 1000m, Quantity = 1000 }
                    ]
                }
            ]
        };

        var cal = VnSettlementCalendar.Build(portfolio, now);

        Assert.Equal(2, cal.Count);
        Assert.Equal(new DateTime(2026, 6, 11), cal[0].Day);
        Assert.Equal(new DateTime(2026, 6, 20), cal[1].Day);
    }
}
