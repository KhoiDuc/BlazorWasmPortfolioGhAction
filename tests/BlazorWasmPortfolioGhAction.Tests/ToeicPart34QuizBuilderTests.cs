using System.IO;
using System.Linq;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicPart34QuizBuilderTests
{
    private static ToeicPart34Data Load(string lang = "vi")
    {
        var path = ToeicJsonTest.FindDataPath($"toeic-part34.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        return JsonSerializer.Deserialize<ToeicPart34Data>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void SessionHasTenValidQuestions()
    {
        var data = Load();
        var session = ToeicPart34QuizBuilder.BuildSession(data, ToeicPart34QuizBuilder.DefaultSessionSize, new System.Random(12345));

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
            var session = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(seed));
            var kinds = session.Select(q => q.Kind).Distinct().ToList();
            Assert.Equal(4, kinds.Count);
        }
    }

    [Fact]
    public void SameSeedProducesIdenticalSession()
    {
        var data = Load();
        var a = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(777));
        var b = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(777));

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
        var a = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(1));
        var b = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(2));
        Assert.NotEqual(a.Select(q => q.Id).ToList(), b.Select(q => q.Id).ToList());
    }

    [Fact]
    public void CorrectAnswerMatchesTheSourcePairForEveryKind()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var byId = data.Items.ToDictionary(i => i.Id);
            for (var seed = 0; seed < 15; seed++)
            {
                var session = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(seed));
                foreach (var q in session)
                {
                    var source = byId[q.RelatedId];
                    var correct = q.Options[q.CorrectIndex];

                    switch (q.Kind)
                    {
                        case Part34QuestionKind.OriginalToParaphrase:
                            Assert.Equal(source.Original, q.Prompt);
                            Assert.Equal(source.Paraphrase, correct);
                            break;
                        case Part34QuestionKind.ParaphraseToOriginal:
                            Assert.Equal(source.Paraphrase, q.Prompt);
                            Assert.Equal(source.Original, correct);
                            break;
                        case Part34QuestionKind.MeaningToParaphrase:
                            Assert.Equal(source.Vi, q.Prompt);
                            Assert.Equal(source.Paraphrase, correct);
                            break;
                        case Part34QuestionKind.MeaningToOriginal:
                            Assert.Equal(source.Vi, q.Prompt);
                            Assert.Equal(source.Original, correct);
                            break;
                    }

                    Assert.Contains(source.Original, q.Explanation);
                    Assert.Contains(source.Paraphrase, q.Explanation);
                    Assert.Contains(source.Vi, q.Explanation);
                }
            }
        }
    }

    [Fact]
    public void ManySeedsAlwaysYieldValidFullSessions()
    {
        var data = Load();
        for (var seed = 0; seed < 25; seed++)
        {
            var session = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(seed));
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
            var session = ToeicPart34QuizBuilder.BuildSession(data, 10, new System.Random(seed));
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
    public void RequestingMoreThanAvailableStopsAtDistinctPromptLimit()
    {
        var data = Load();
        var session = ToeicPart34QuizBuilder.BuildSession(data, 2000, new System.Random(42));
        // 172 items * 3 distinct prompt sources (original, paraphrase, meaning) = 516 max distinct prompts.
        Assert.Equal(516, session.Count);
        Assert.Equal(session.Count, session.Select(q => q.Prompt).Distinct(System.StringComparer.OrdinalIgnoreCase).Count());
    }
}
