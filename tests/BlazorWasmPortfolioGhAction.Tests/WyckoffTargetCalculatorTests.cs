using BlazorWasmPortfolioGhAction.Models.Trading.VnDesk;
using BlazorWasmPortfolioGhAction.Services.Trading.VnDesk;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class WyckoffTargetCalculatorTests
{
    private static StockData Bar(int i, decimal low, decimal high) => new()
    {
        Date = new DateTime(2026, 1, 1).AddDays(i), Low = low, High = high, Close = (low + high) / 2, Volume = 1000,
    };

    private static List<StockData> Zone() =>
        Enumerable.Range(0, 70).Select(i => Bar(i, 72.1m, i == 35 ? 85.99m : 80m)).ToList();

    [Fact]
    public void Height_target_is_zone_low_minus_zone_height_and_counts_held_sessions()
    {
        var bars = Zone();
        bars.Add(Bar(70, 65m, 70m));
        bars.Add(Bar(71, 58m, 62m));
        bars.AddRange(Enumerable.Range(72, 5).Select(i => Bar(i, 60m, 64m)));

        var r = WyckoffTargetCalculator.Compute("MWG", bars)!;

        Assert.Equal(72.1m - (85.99m - 72.1m), r.HeightTarget);
        Assert.True(r.HeightHit);
        Assert.True(r.PfHit);
        Assert.Equal(58m, r.Bottom);
        Assert.Equal(5, r.HeldSessions);
    }

    [Fact]
    public void Bonus_share_jump_is_adjusted_so_old_zone_scales_down()
    {
        // Zone bars are quoted 2x (pre-split); the close halves at index 70.
        var bars = Enumerable.Range(0, 70).Select(i => Bar(i, 144.2m, i == 35 ? 171.98m : 160m)).ToList();
        bars.Add(Bar(70, 65m, 70m));
        bars.Add(Bar(71, 58m, 62m));
        bars.AddRange(Enumerable.Range(72, 5).Select(i => Bar(i, 60m, 64m)));

        var r = WyckoffTargetCalculator.Compute("PNJ", bars)!;

        Assert.True(r.ZoneHigh < 100m);
    }

    [Fact]
    public void Null_when_no_target_reached()
    {
        var bars = Zone();
        bars.AddRange(Enumerable.Range(70, 5).Select(i => Bar(i, 71m, 75m)));

        Assert.Null(WyckoffTargetCalculator.Compute("X", bars));
    }

    [Fact]
    public void Deep_bottom_is_fast_drop_and_height_target_matches()
    {
        var bars = Enumerable.Range(0, 70).Select(i => Bar(i, 34.55m, i == 35 ? 53m : 45m)).ToList();
        var p = 39m;
        for (var i = 70; i < 96; i++) { p *= 0.93m; bars.Add(Bar(i, p * 0.98m, p * 1.02m)); }

        var r = WyckoffTargetCalculator.Compute("DCL", bars)!;

        Assert.Equal(16.1m, r.HeightTarget);
        Assert.Equal(WyckoffStatus.FastDrop, r.Status);
    }
}
