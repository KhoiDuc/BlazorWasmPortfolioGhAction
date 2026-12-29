using System.IO;
using System.Linq;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicPart56QuizBuilderTests
{
    private static ToeicPart56Data Load(string lang = "vi")
    {
        var path = ToeicJsonTest.FindDataPath($"toeic-part56.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        return JsonSerializer.Deserialize<ToeicPart56Data>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void SessionHasTenValidQuestions()
    {
        var data = Load();
        var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(12345));

        Assert.Equal(10, session.Count);
        Assert.Equal(session.Count, session.Select(q => q.Id).Distinct().Count());
        Assert.Equal(session.Count, session.Select(q => q.Prompt).Distinct(System.StringComparer.OrdinalIgnoreCase).Count());

        foreach (var q in session)
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Id));
            Assert.False(string.IsNullOrWhiteSpace(q.Prompt));
            Assert.False(string.IsNullOrWhiteSpace(q.Explanation));
            Assert.False(string.IsNullOrWhiteSpace(q.RelatedId));
            Assert.Equal(4, q.Options.Count);
            Assert.Equal(4, q.Options.Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(q.Options, o => Assert.False(string.IsNullOrWhiteSpace(o)));
            Assert.InRange(q.CorrectIndex, 0, 3);
            Assert.False(string.IsNullOrWhiteSpace(q.Options[q.CorrectIndex]));
        }
    }

    [Fact]
    public void SessionCoversAllFourQuestionKinds()
    {
        var data = Load();
        for (var seed = 0; seed < 20; seed++)
        {
            var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(seed));
            var kinds = session.Select(q => q.Kind).Distinct().ToList();
            Assert.Equal(4, kinds.Count);
        }
    }

    [Fact]
    public void SameSeedProducesIdenticalSession()
    {
        var data = Load();
        var a = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(777));
        var b = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(777));

        Assert.Equal(a.Count, b.Count);
        for (var i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Id, b[i].Id);
            Assert.Equal(a[i].Kind, b[i].Kind);
            Assert.Equal(a[i].Prompt, b[i].Prompt);
            Assert.Equal(a[i].Options, b[i].Options);
            Assert.Equal(a[i].CorrectIndex, b[i].CorrectIndex);
        }
    }

    [Fact]
    public void DifferentSeedsProduceDifferentSessions()
    {
        var data = Load();
        var a = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(1));
        var b = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(2));
        Assert.NotEqual(a.Select(q => q.Id).ToList(), b.Select(q => q.Id).ToList());
    }

    [Fact]
    public void ClozeAndWordFormPromptsContainBlank()
    {
        var data = Load();
        foreach (var seed in new[] { 1, 2, 3, 4, 5 })
        {
            var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(seed));
            foreach (var q in session.Where(q => q.Kind is Part56QuestionKind.PatternCloze or Part56QuestionKind.WordForm))
            {
                Assert.Contains("___", q.Prompt);
                Assert.DoesNotContain("___", q.Options[q.CorrectIndex]);
                Assert.Contains(q.Options[q.CorrectIndex], q.Explanation, System.StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void ManySeedsAlwaysYieldValidFullSessions()
    {
        var data = Load();
        for (var seed = 0; seed < 100; seed++)
        {
            var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(seed));
            Assert.Equal(10, session.Count);
            Assert.Equal(session.Count, session.Select(q => q.Id).Distinct().Count());
            foreach (var q in session)
            {
                Assert.Equal(4, q.Options.Count);
                Assert.Equal(4, q.Options.Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
                Assert.InRange(q.CorrectIndex, 0, 3);
            }
        }
    }

    [Fact]
    public void EnglishDataAlsoBuildsFullSessions()
    {
        var data = Load("en");
        for (var seed = 0; seed < 10; seed++)
        {
            var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(seed));
            Assert.Equal(10, session.Count);
            Assert.Equal(4, session.Select(q => q.Kind).Distinct().Count());
            foreach (var q in session)
            {
                Assert.Equal(4, q.Options.Count);
                Assert.InRange(q.CorrectIndex, 0, 3);
            }
        }
    }

    [Fact]
    public void PatternClozeCorrectAnswerFillsTheBlankForTheSourcePhrase()
    {
        var data = Load();
        // Force only pattern cloze candidates by sampling many sessions and checking all pattern items.
        var checkedAnswers = 0;
        for (var seed = 0; seed < 40 && checkedAnswers < 10; seed++)
        {
            var session = ToeicPart56QuizBuilder.BuildSession(data, 10, new Random(seed));
            foreach (var q in session.Where(q => q.Kind == Part56QuestionKind.PatternCloze))
            {
                var source = data.CommonPhrases.FirstOrDefault(p => p.Id == q.RelatedId);
                if (source is null) continue;
                Assert.Equal(source.Answer!.Trim(), q.Options[q.CorrectIndex], ignoreCase: true);
                Assert.StartsWith(source.Cloze!, q.Prompt, System.StringComparison.Ordinal);
                Assert.Contains(source.Answer!.Trim(), source.En, System.StringComparison.OrdinalIgnoreCase);
                checkedAnswers++;
            }
        }
        Assert.True(checkedAnswers > 0);
    }
}
