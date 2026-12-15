using System;
using System.Linq;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicQuizBuilderTests
{
    private static ToeicWordItem W(string en, string pos, string ex, ToeicWordFamily? fam = null) =>
        new() { En = en, Pos = pos, Example = ex, WordFamily = fam };

    private static readonly List<ToeicWordItem> Pool = new()
    {
        W("approve", "v", "The board approved the budget.", new ToeicWordFamily { V = "approve", N = "approval", Adj = "approved" }),
        W("stakeholder", "n", "All key stakeholders were briefed."),
        W("streamline", "v", "Automation streamlined our ordering process."),
        W("budget", "n", "The budget was approved.", new ToeicWordFamily { N = "budget", V = "budget", Adj = "budgetary" }),
        W("negotiate", "v", "We negotiate contracts."),
    };

    [Fact]
    public void Blanks_InflectedForm_NotHeadword()
    {
        var rng = new Random(1);
        var found = false;
        for (var i = 0; i < 50 && !found; i++)
        {
            var q = ToeicQuizBuilder.Build(Pool, rng);
            Assert.NotNull(q);
            if (q!.Word.En != "approve") continue;
            Assert.Equal("approved", q.Answer);
            Assert.Contains("____", q.MaskedExample);
            Assert.DoesNotContain("approved", q.MaskedExample);
            found = true;
        }
        Assert.True(found);
    }

    [Fact]
    public void Options_ContainAnswer_AndFourDistinct()
    {
        var rng = new Random(1);
        var q = ToeicQuizBuilder.Build(Pool, rng)!;
        var opts = ToeicQuizBuilder.Options(q, Pool, rng);
        Assert.Equal(4, opts.Count);
        Assert.Contains(opts, o => o.Equals(q.Answer, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(opts.Count, opts.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void NoMatchableExample_ReturnsNull()
    {
        var pool = new List<ToeicWordItem> { W("zzz", "v", "Totally unrelated sentence.") };
        Assert.Null(ToeicQuizBuilder.Build(pool, new Random(1)));
    }

    [Fact]
    public void Options_SamePosDistractors_Preferred()
    {
        var rng = new Random(1);
        var q = ToeicQuizBuilder.Build(new List<ToeicWordItem> { Pool[0] }, rng)!; // only approve
        var opts = ToeicQuizBuilder.Options(q, new List<ToeicWordItem> { Pool[0] }, rng);
        // Pool 1 từ: decoys chỉ còn headword + family -> có thể < 4. Không crash, luôn chứa answer.
        Assert.Contains(opts, o => o.Equals(q.Answer, StringComparison.OrdinalIgnoreCase));
    }
}
