using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

public class ToeicScoreCalculatorTests
{
    [Fact]
    public void Milestones_contain_2025_650_and_2026_703()
    {
        var milestones = ToeicScoreCalculator.PersonalMilestones;

        Assert.Equal(2, milestones.Count);
        Assert.Equal(2025, milestones[0].Year);
        Assert.Equal(650, milestones[0].TotalScore);
        Assert.Equal(2026, milestones[1].Year);
        Assert.Equal(703, milestones[1].TotalScore);
    }

    [Fact]
    public void Milestones_are_chronological_and_improving()
    {
        var milestones = ToeicScoreCalculator.PersonalMilestones;

        for (var i = 1; i < milestones.Count; i++)
        {
            Assert.True(milestones[i].Year > milestones[i - 1].Year, "milestones must be in ascending year order");
            Assert.True(milestones[i].TotalScore > milestones[i - 1].TotalScore, "later milestones must score higher");
        }

        Assert.InRange(milestones[^1].TotalScore - milestones[0].TotalScore, 1, 989);
    }

    [Theory]
    [InlineData(650, "B1")]
    [InlineData(703, "B1")]
    [InlineData(945, "C1")]
    [InlineData(944, "B2")]
    [InlineData(785, "B2")]
    [InlineData(784, "B1")]
    [InlineData(550, "B1")]
    [InlineData(549, "A2")]
    [InlineData(225, "A2")]
    [InlineData(224, "A1")]
    public void Cefr_maps_official_ets_boundaries(int total, string expected) =>
        Assert.Equal(expected, ToeicScoreCalculator.Cefr(total));

    [Theory]
    [InlineData(0, 5)]
    [InlineData(100, 495)]
    [InlineData(-5, 5)]
    [InlineData(500, 495)]
    public void Listening_and_reading_are_clamped(int raw, int expected)
    {
        Assert.Equal(expected, ToeicScoreCalculator.ListeningScaled(raw));
        Assert.Equal(expected, ToeicScoreCalculator.ReadingScaled(raw));
    }

    [Fact]
    public void Scaled_scores_are_monotonic()
    {
        for (var raw = 1; raw <= 100; raw++)
        {
            Assert.True(ToeicScoreCalculator.ListeningScaled(raw) >= ToeicScoreCalculator.ListeningScaled(raw - 1));
            Assert.True(ToeicScoreCalculator.ReadingScaled(raw) >= ToeicScoreCalculator.ReadingScaled(raw - 1));
        }
    }
}
