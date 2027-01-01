using System.Globalization;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

/// <summary>
/// Pure ETS-style raw-to-scaled score conversion shared by the score calculator and mock test.
/// </summary>
public static class ToeicScoreCalculator
{
    public static int ClampRaw(int raw) => Math.Clamp(raw, 0, 100);

    public static int ListeningScaled(int raw)
    {
        raw = ClampRaw(raw);
        if (raw <= 0) return 5;
        if (raw <= 15) return 5 + (raw * 2);
        if (raw <= 25) return 35 + (raw - 15) * 6;
        if (raw <= 35) return 95 + (raw - 25) * 6;
        if (raw <= 45) return 155 + (raw - 35) * 6;
        if (raw <= 55) return 215 + (raw - 45) * 6;
        if (raw <= 65) return 275 + (raw - 55) * 6;
        if (raw <= 75) return 335 + (raw - 65) * 6;
        if (raw <= 85) return 395 + (raw - 75) * 5;
        if (raw <= 95) return 445 + (raw - 85) * 4;
        return Math.Min(495, 485 + (raw - 95) * 2);
    }

    public static int ReadingScaled(int raw)
    {
        raw = ClampRaw(raw);
        if (raw <= 0) return 5;
        if (raw <= 15) return 5 + (raw * 2);
        if (raw <= 25) return 35 + (raw - 15) * 5;
        if (raw <= 35) return 85 + (raw - 25) * 6;
        if (raw <= 45) return 145 + (raw - 35) * 6;
        if (raw <= 55) return 205 + (raw - 45) * 6;
        if (raw <= 65) return 265 + (raw - 55) * 6;
        if (raw <= 75) return 325 + (raw - 65) * 5;
        if (raw <= 85) return 375 + (raw - 75) * 5;
        if (raw <= 95) return 425 + (raw - 85) * 5;
        return Math.Min(495, 475 + (raw - 95) * 4);
    }

    /// <summary>
    /// Maps a total TOEIC L&amp;R score (10-990) to its ETS CEFR band:
    /// C1 >= 945, B2 >= 785, B1 >= 550, A2 >= 225, A1 &lt; 225.
    /// </summary>
    public static string Cefr(float total)
    {
        if (total >= 945) return "C1";
        if (total >= 785) return "B2";
        if (total >= 550) return "B1";
        if (total >= 225) return "A2";
        return "A1";
    }

    /// <summary>
    /// Personal TOEIC score milestones taken by the learner (year -> total score).
    /// </summary>
    public static IReadOnlyList<ToeicScoreMilestone> PersonalMilestones { get; } = new[]
    {
        new ToeicScoreMilestone(2025, 650),
        new ToeicScoreMilestone(2026, 703),
    };
}

public sealed record ToeicScoreMilestone(int Year, int TotalScore);
