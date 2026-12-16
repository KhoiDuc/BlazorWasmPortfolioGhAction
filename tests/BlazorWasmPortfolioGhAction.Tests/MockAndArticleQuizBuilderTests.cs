using System;
using System.Linq;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.DevLearning;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class MockAndArticleQuizBuilderTests
{
    private static ToeicData MockData()
    {
        var data = new ToeicData();
        data.GrammarTopics.Add(new ToeicGrammarTopic
        {
            Id = "g1",
            MiniQuiz =
            {
                new ToeicMiniQuiz { Question = "She ___ to work.", Options = { "go", "goes", "going" }, CorrectIndex = 1 },
                new ToeicMiniQuiz { Question = "She ___ to work.", Options = { "go", "goes", "going" }, CorrectIndex = 1 },
                new ToeicMiniQuiz { Question = "", Options = { "a", "b" }, CorrectIndex = 0 },
                new ToeicMiniQuiz { Question = "Single option", Options = { "a" }, CorrectIndex = 0 },
            }
        });
        data.VocabCategories.Add(new ToeicVocabCategory
        {
            Id = "c1",
            Items =
            {
                new ToeicWordItem { En = "approve", Pos = "v", Example = "The board approved the budget.", WordFamily = new ToeicWordFamily { V = "approve", N = "approval", Adj = "approved" } },
                new ToeicWordItem { En = "budget", Pos = "n", Example = "The budget was approved.", WordFamily = new ToeicWordFamily { N = "budget", V = "budget", Adj = "budgetary" } },
                new ToeicWordItem { En = "negotiate", Pos = "v", Example = "We negotiate contracts." },
            }
        });
        return data;
    }

    [Fact]
    public void MockTest_DedupesPrompts_AndKeepsCorrectIndexValid()
    {
        var qs = ToeicMockTestBuilder.Build(MockData(), 10, new Random(3));
        Assert.NotEmpty(qs);
        Assert.True(qs.Count <= 10);
        Assert.Equal(qs.Count, qs.Select(q => q.Prompt.Trim().ToLowerInvariant()).Distinct().Count());
        Assert.Single(qs, q => q.Prompt == "She ___ to work.");
        Assert.DoesNotContain(qs, q => string.IsNullOrWhiteSpace(q.Prompt) || q.Prompt == "Single option");
        Assert.All(qs, q => Assert.InRange(q.CorrectIndex, 0, q.Options.Count - 1));
    }

    [Fact]
    public void MockTest_SameSeed_SameResult()
    {
        var a = ToeicMockTestBuilder.Build(MockData(), 8, new Random(7)).Select(q => q.Id);
        var b = ToeicMockTestBuilder.Build(MockData(), 8, new Random(7)).Select(q => q.Id);
        Assert.Equal(a, b);
    }

    private static DevArticle Article(int sections) => new()
    {
        Sections = Enumerable.Range(0, sections).Select(i => new DevArticleSection
        {
            Heading = $"Heading {i}",
            Paragraphs = { $"This is a sufficiently long paragraph number {i} used for the quiz excerpt." }
        }).ToList()
    };

    [Fact]
    public void ArticleQuiz_TooFewSections_ReturnsEmpty()
    {
        Assert.Empty(DevArticleQuizBuilder.Build(Article(1), new Random(1)));
        Assert.Empty(DevArticleQuizBuilder.Build(new DevArticle(), new Random(1)));
    }

    [Fact]
    public void ArticleQuiz_CorrectIndexPointsAtHeading_NoDuplicateOptions()
    {
        var qs = DevArticleQuizBuilder.Build(Article(6), new Random(5), 3);
        Assert.Equal(3, qs.Count);
        foreach (var q in qs)
        {
            Assert.Equal(q.CorrectHeading, q.Options[q.CorrectIndex]);
            Assert.Equal(q.Options.Count, q.Options.Distinct().Count());
        }
    }
}
