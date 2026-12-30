using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Speaking;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class SpeakingIdiomsQuizBuilderTests
{
    private static SpeakingIdiomData Load(string lang = "vi")
    {
        var path = ToeicJsonTest.FindDataPath($"speaking-idioms.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        return JsonSerializer.Deserialize<SpeakingIdiomData>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void SessionHasTenValidQuestions()
    {
        var data = Load();
        var session = SpeakingIdiomQuizBuilder.BuildSession(data, SpeakingIdiomQuizBuilder.DefaultSessionSize, new Random(12345));

        Assert.Equal(10, session.Count);
        Assert.Equal(session.Count, session.Select(q => q.Id).Distinct().Count());
        Assert.Equal(session.Count, session.Select(q => q.Prompt).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(session.Count, session.Select(q => q.RelatedId).Distinct().Count());

        foreach (var q in session)
        {
            Assert.False(string.IsNullOrWhiteSpace(q.Id));
            Assert.False(string.IsNullOrWhiteSpace(q.Prompt));
            Assert.False(string.IsNullOrWhiteSpace(q.Explanation));
            Assert.False(string.IsNullOrWhiteSpace(q.RelatedId));
            Assert.Equal(4, q.Options.Count);
            Assert.Equal(4, q.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(q.Options, o => Assert.False(string.IsNullOrWhiteSpace(o)));
            Assert.InRange(q.CorrectIndex, 0, 3);
            Assert.False(string.IsNullOrWhiteSpace(q.Options[q.CorrectIndex]));
        }
    }

    [Fact]
    public void SessionCoversAllThreeQuestionKinds()
    {
        var data = Load();
        for (var seed = 0; seed < 20; seed++)
        {
            var session = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(seed));
            var kinds = session.Select(q => q.Kind).Distinct().ToList();
            Assert.Equal(3, kinds.Count);
        }
    }

    [Fact]
    public void SameSeedProducesIdenticalSession()
    {
        var data = Load();
        var a = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(777));
        var b = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(777));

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
        var a = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(1));
        var b = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(2));
        Assert.NotEqual(a.Select(q => q.Id).ToList(), b.Select(q => q.Id).ToList());
    }

    [Fact]
    public void CorrectAnswerMatchesSourceItemForEveryKind()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var byId = data.Items.ToDictionary(i => i.Id);
            for (var seed = 0; seed < 15; seed++)
            {
                var session = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(seed));
                foreach (var q in session)
                {
                    var source = byId[q.RelatedId];
                    var correct = q.Options[q.CorrectIndex];

                    switch (q.Kind)
                    {
                        case IdiomQuestionKind.IdiomToMeaning:
                            Assert.Equal(source.Idiom, q.Prompt);
                            Assert.Equal(source.Meaning, correct);
                            break;
                        case IdiomQuestionKind.MeaningToIdiom:
                            Assert.Equal(source.Meaning, q.Prompt);
                            Assert.Equal(source.Idiom, correct);
                            break;
                        case IdiomQuestionKind.ClozeToIdiom:
                            Assert.Contains(SpeakingIdiomQuizBuilder.Blank, q.Prompt);
                            Assert.Equal(source.Idiom, correct);
                            Assert.Equal(
                                SpeakingIdiomQuizBuilder.BuildCloze(source.Example, source.Highlight, source.Idiom),
                                q.Prompt);
                            break;
                    }

                    Assert.Contains(source.Idiom, q.Explanation);
                    Assert.Contains(source.Meaning, q.Explanation);
                    Assert.Contains(source.Example, q.Explanation);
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
            var session = SpeakingIdiomQuizBuilder.BuildSession(data, 10, new Random(seed));
            Assert.Equal(10, session.Count);
            Assert.Equal(session.Count, session.Select(q => q.Id).Distinct().Count());
            Assert.Equal(session.Count, session.Select(q => q.Prompt).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            foreach (var q in session)
            {
                Assert.Equal(4, q.Options.Count);
                Assert.Equal(4, q.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.InRange(q.CorrectIndex, 0, 3);
            }
        }
    }

    [Fact]
    public void BuildClozeReplacesTheHighlightedSegment()
    {
        Assert.Equal(
            "Cooking noodles is _____, even for me.",
            SpeakingIdiomQuizBuilder.BuildCloze("Cooking noodles is a piece of cake, even for me.", "a piece of cake", "a piece of cake"));

        Assert.Equal(
            "I'm _____ about studying abroad or staying in Vietnam.",
            SpeakingIdiomQuizBuilder.BuildCloze("I'm in two minds about studying abroad or staying in Vietnam.", "in two minds", "be in two minds"));
    }

    [Fact]
    public void BuildClozeReturnsEmptyWhenTargetIsMissing()
    {
        Assert.Equal("", SpeakingIdiomQuizBuilder.BuildCloze(null, "x", "x"));
        Assert.Equal("", SpeakingIdiomQuizBuilder.BuildCloze("Example text", "not there", "also not there"));
        Assert.Equal("", SpeakingIdiomQuizBuilder.BuildCloze("Example text", "", ""));
    }

    [Fact]
    public void HandlesEmptyDataGracefully()
    {
        var empty = new SpeakingIdiomData();
        var session = SpeakingIdiomQuizBuilder.BuildSession(empty, 10, new Random(1));
        Assert.Empty(session);
    }
}
