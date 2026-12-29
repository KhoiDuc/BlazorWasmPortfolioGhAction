using System.IO;
using System.Linq;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class DevLearningJsonTest
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    [Fact]
    public void TestDevLearningJsonDeserialization()
    {
        var data = DevLearningData.LoadIndex();
        Assert.NotEmpty(data.SeriesList);
    }

    [Fact]
    public void TestAllSeriesCategoriesMapped()
    {
        var data = DevLearningData.LoadIndex();
        Assert.NotEmpty(data.SeriesList);

        var validCategories = new HashSet<string> { "devops", "backend", "cloud", "ai", "standards" };

        foreach (var s in data.SeriesList)
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Category), $"Series {s.Id} has empty category");
            Assert.Contains(s.Category.ToLowerInvariant(), validCategories);
        }
    }

    [Fact]
    public void TestArticlesStartFromLesson1AndSequential()
    {
        var data = DevLearningData.LoadIndex();
        Assert.NotEmpty(data.SeriesList);

        foreach (var s in data.SeriesList)
        {
            Assert.NotEmpty(s.Articles);
            Assert.Equal("Bài 1", s.Articles[0].LessonNumber);

            for (int i = 0; i < s.Articles.Count; i++)
            {
                Assert.Equal($"Bài {i + 1}", s.Articles[i].LessonNumber);
            }
        }
    }

    [Fact]
    public void TestNoCorruptedArrowsInJson()
    {
        // Check the index and every split series file.
        var indexPath = DevLearningData.FindDataPath("dev-learning-index.json");
        Assert.DoesNotContain("$ ightarrow$", File.ReadAllText(indexPath));

        var data = DevLearningData.LoadIndex();
        var seriesDir = Path.Combine(Path.GetDirectoryName(indexPath)!, "dev-learning");
        foreach (var s in data.SeriesList)
        {
            var seriesPath = Path.Combine(seriesDir, s.Id + ".json");
            Assert.True(File.Exists(seriesPath), $"Series file missing for {s.Id}");
            var json = File.ReadAllText(seriesPath);
            Assert.DoesNotContain("$ ightarrow$", json);
            Assert.DoesNotContain("$ ightarrow", json);
        }
    }

    [Fact]
    public void TestEveryIndexSeriesHasFullSeriesFileWithMatchingArticles()
    {
        var data = DevLearningData.LoadIndex();
        Assert.NotEmpty(data.SeriesList);

        foreach (var s in data.SeriesList)
        {
            var full = DevLearningData.LoadSeries(s.Id);
            Assert.Equal(s.Id, full.Id);
            Assert.Equal(s.Category, full.Category);
            Assert.Equal(s.Articles.Count, full.Articles.Count);

            for (int i = 0; i < s.Articles.Count; i++)
            {
                Assert.Equal(s.Articles[i].Id, full.Articles[i].Id);
                Assert.Equal($"Bài {i + 1}", full.Articles[i].LessonNumber);
                Assert.NotEmpty(full.Articles[i].Sections);
            }
        }
    }

    [Fact]
    public void TestLevelLabelsExistAndRankable()
    {
        // DevLearning.razor.cs derives badge color/icon/filter from the EN level label (GetLevelRank).
        foreach (var a in DevLearningData.LoadIndex().SeriesList.SelectMany(s => s.Articles))
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Level), $"{a.Id} has empty level");
            Assert.False(string.IsNullOrWhiteSpace(a.LevelVi), $"{a.Id} has empty levelVi");
            var l = a.Level.Trim().ToLowerInvariant();
            Assert.Contains(l, new[] { "beginner", "low / fresher", "intermediate", "mid / middle", "advanced", "architecture", "production", "high / senior" });
        }
    }

    [Fact]
    public void TestCalloutTypesRenderableAndCountBadgesMatch()
    {
        foreach (var s in DevLearningData.LoadIndex().SeriesList)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s.Badge, @"^(\d+) Bài Viết$");
            if (m.Success) Assert.Equal(s.Articles.Count, int.Parse(m.Groups[1].Value));

            foreach (var sec in DevLearningData.LoadSeries(s.Id).Articles.SelectMany(a => a.Sections))
            {
                Assert.Equal(sec.Paragraphs.Count, sec.ParagraphsVi.Count);
                if (!string.IsNullOrEmpty(sec.CalloutType))
                    Assert.Contains(sec.CalloutType, new[] { "tip", "warning", "info" });
            }
        }
    }

    [Theory]
    [InlineData(@"Dev $\rightarrow$ Staging", "Dev → Staging")]
    [InlineData(@"Dev $\\rightarrow$ Staging", "Dev → Staging")]
    [InlineData(@"Dev \rightarrow Staging", "Dev → Staging")]
    [InlineData(@"$\rightarrow$", "→")]
    [InlineData(@"$\\rightarrow$", "→")]
    [InlineData("Dev $ ightarrow$ Staging", "Dev → Staging")]
    [InlineData("Dev $\r\nightarrow$ Staging", "Dev → Staging")]
    [InlineData("Dev $\nightarrow$ Staging", "Dev → Staging")]
    public void TestCleanText(string input, string expected)
    {
        var cleaned = CleanText(input);
        Assert.Equal(expected, cleaned);
    }

    public static string CleanText(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var res = System.Text.RegularExpressions.Regex.Replace(text, @"\$[^$\w]*?\\*r?ightarrow[^$\w]*?\$|\\+r?ightarrow|[\r\n\t]+ightarrow", "→", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        res = System.Text.RegularExpressions.Regex.Replace(res, @"\$[^$\w]*?\\*l?eftarrow[^$\w]*?\$|\\+l?eftarrow|[\r\n\t]+eftarrow", "←", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        res = System.Text.RegularExpressions.Regex.Replace(res, @"\$[^$\w]*?\\+to[^$\w]*?\$|\\+to", "→", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return res;
    }
}
