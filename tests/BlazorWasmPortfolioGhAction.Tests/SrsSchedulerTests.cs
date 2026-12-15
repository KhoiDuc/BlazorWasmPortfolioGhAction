using System;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class SrsSchedulerTests
{
    private static readonly DateTime T0 = new(2026, 12, 15, 9, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void NewWord_GoodDueIn3Days_EasyDueIn7Days()
    {
        var (s1, due1) = SrsScheduler.Next(0, 2, T0);
        Assert.Equal(1, s1);
        Assert.Equal(T0.Date.AddDays(3), due1.Date);   // stage 1 -> 3 days

        var (s2, due2) = SrsScheduler.Next(0, 3, T0);
        Assert.Equal(2, s2);
        Assert.Equal(T0.Date.AddDays(7), due2.Date);   // stage 2 -> 7 days
    }

    [Fact]
    public void Again_ResetsStage_DueTomorrow()
    {
        var (s, due) = SrsScheduler.Next(4, 0, T0);
        Assert.Equal(0, s);
        Assert.Equal(T0.Date.AddDays(1), due.Date);
    }

    [Fact]
    public void Hard_KeepsStage_HalvesInterval()
    {
        var (s, due) = SrsScheduler.Next(2, 1, T0);    // stage 2 -> 7d /2 = 3d
        Assert.Equal(2, s);
        Assert.Equal(T0.Date.AddDays(3), due.Date);
    }

    [Fact]
    public void Stage_NeverExceedsLadder()
    {
        var (s, _) = SrsScheduler.Next(4, 3, T0);
        Assert.Equal(4, s);
        var (s2, _) = SrsScheduler.Next(4, 2, T0);
        Assert.Equal(4, s2);
    }

    [Fact]
    public void IsDue_TodayOrPast_True()
    {
        Assert.True(SrsScheduler.IsDue(T0.Date, T0));
        Assert.True(SrsScheduler.IsDue(T0.AddDays(-3), T0));
        Assert.False(SrsScheduler.IsDue(T0.AddDays(1), T0));
    }
}
