using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Models.Trading.Tcbs;
using BlazorWasmPortfolioGhAction.Services.Trading.Tcbs;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class TcbsPortfolioSyncTests
{
    [Fact]
    public void Apply_quantity_increase_preserves_history_and_adds_adjustment_lot()
    {
        var position = new BrokerPosition
        {
            Symbol = "VNM",
            Buys = [new BrokerLot { Price = 60m, Quantity = 100m }],
            Sells = [new BrokerSell { Price = 70m, Quantity = 20m }],
        };
        var portfolio = new BrokerPortfolio { Positions = [position] };
        var assets = new[] { new TcbsAsset { Symbol = "VNM", Quantity = 100m, AvgPrice = 65m } };
        var selected = new[] { new TcbsSyncRow { Symbol = "VNM", Action = "Khớp KL", Selected = true } };

        TcbsPortfolioSync.Apply(portfolio, selected, assets, []);

        Assert.Equal(2, position.Buys.Count);
        Assert.Single(position.Sells);
        Assert.Equal(20m, position.Buys[1].Quantity);
    }

    [Fact]
    public void Apply_quantity_decrease_preserves_history_and_adds_warning_note()
    {
        var position = new BrokerPosition
        {
            Symbol = "FPT",
            Buys = [new BrokerLot { Price = 100m, Quantity = 100m }],
            Sells = [new BrokerSell { Price = 110m, Quantity = 10m }],
        };
        var portfolio = new BrokerPortfolio { Positions = [position] };
        var assets = new[] { new TcbsAsset { Symbol = "FPT", Quantity = 80m, AvgPrice = 100m } };
        var selected = new[] { new TcbsSyncRow { Symbol = "FPT", Action = "Khớp KL", Selected = true } };

        TcbsPortfolioSync.Apply(portfolio, selected, assets, []);

        Assert.Single(position.Buys);
        Assert.Single(position.Sells);
        Assert.Contains(position.Notes, note => note.Text.Contains("chưa tự tạo giao dịch", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Apply_match_twice_does_not_duplicate_lot()
    {
        var position = new BrokerPosition { Symbol = "VNM" };
        var portfolio = new BrokerPortfolio { Positions = [position] };
        TcbsMatch[] matches = [new TcbsMatch { Symbol = "VNM", Side = "NB", Price = 60m, Quantity = 10m, TradeId = "T1" }];
        var selected = new[] { new TcbsSyncRow { Symbol = "VNM", Action = "Thêm lần mua", Selected = true } };

        TcbsPortfolioSync.Apply(portfolio, selected, [], matches);
        TcbsPortfolioSync.Apply(portfolio, selected, [], matches);

        Assert.Single(position.Buys);
    }
}
