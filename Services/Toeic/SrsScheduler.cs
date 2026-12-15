namespace BlazorWasmPortfolioGhAction.Services.Toeic;

/// <summary>
/// Pure spaced-repetition scheduler (SM-2 lite). No I/O: callers persist the returned state.
/// ponytail: fixed ladder 1/3/7/16/35 days, no ease factor. Upgrade to full SM-2 if retention drops.
/// </summary>
public static class SrsScheduler
{
    private static readonly int[] Ladder = { 1, 3, 7, 16, 35 };

    /// <summary>grade: 0 = Again, 1 = Hard, 2 = Good, 3 = Easy.</summary>
    public static (int Stage, DateTime Due) Next(int stage, int grade, DateTime now)
    {
        var s = grade switch
        {
            0 => 0,
            1 => stage,
            2 => Math.Min(stage + 1, Ladder.Length - 1),
            _ => Math.Min(stage + 2, Ladder.Length - 1),
        };
        var days = Ladder[s];
        if (grade == 1) days = Math.Max(1, days / 2);
        return (s, now.Date.AddDays(days).ToUniversalTime());
    }

    public static bool IsDue(DateTime due, DateTime now) => due.Date <= now.Date;
}

/// <summary>Persisted per-word SRS state (JSON in localStorage).</summary>
public sealed class SrsEntry
{
    public int Stage { get; set; }
    public DateTime Due { get; set; }
    public int Lapses { get; set; }
}
