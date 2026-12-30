using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Speaking;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class SpeakingCollocationsQuizBuilderTests
{
    private static SpeakingCollocationData Load(string lang = "vi")
    {
        var path = ToeicJsonTest.FindDataPath($"speaking-collocations.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        return JsonSerializer.Deserialize<SpeakingCollocationData>(
            File.ReadAllText(path),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    }

    [Fact]
    public void SessionHasTenValidQuestions()
    {
        var data = Load();
        var session = SpeakingCollocationQuizBuilder.BuildSession(data, SpeakingCollocationQuizBuilder.DefaultSessionSize, new Random(12345));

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
            Assert.False(string.IsNullOrWhiteSpace(q.Topic));
            Assert.False(string.IsNullOrWhiteSpace(q.Level));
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
            var session = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(seed));
            var kinds = session.Select(q => q.Kind).Distinct().ToList();
            Assert.Equal(3, kinds.Count);
        }
    }

    [Fact]
    public void SameSeedProducesIdenticalSession()
    {
        var data = Load();
        var a = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(777));
        var b = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(777));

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
        var a = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(1));
        var b = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(2));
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
                var session = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(seed));
                foreach (var q in session)
                {
                    var source = byId[q.RelatedId];
                    var correct = q.Options[q.CorrectIndex];

                    switch (q.Kind)
                    {
                        case CollocationQuestionKind.CollocationToMeaning:
                            Assert.Equal(source.Collocation, q.Prompt);
                            Assert.Equal(source.Meaning, correct);
                            break;
                        case CollocationQuestionKind.MeaningToCollocation:
                            Assert.Equal(source.Meaning, q.Prompt);
                            Assert.Equal(source.Collocation, correct);
                            break;
                        case CollocationQuestionKind.MissingWord:
                            var word = SpeakingCollocationQuizBuilder.PickTargetWord(source.Collocation);
                            Assert.Equal(word, correct);
                            Assert.Equal(SpeakingCollocationQuizBuilder.BlankWord(source.Collocation, word), q.Prompt);
                            Assert.Contains(SpeakingCollocationQuizBuilder.Blank, q.Prompt);
                            Assert.All(q.Options, o => Assert.DoesNotContain(' ', o.Trim()));
                            break;
                    }

                    Assert.Contains(source.Collocation, q.Explanation);
                    Assert.Contains(source.Meaning, q.Explanation);
                    Assert.Equal(source.Topic, q.Topic);
                    Assert.Equal(source.Level, q.Level);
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
            var session = SpeakingCollocationQuizBuilder.BuildSession(data, 10, new Random(seed));
            Assert.Equal(10, session.Count);
            Assert.Equal(session.Count, session.Select(q => q.Id).Distinct().Count());
            Assert.Equal(session.Count, session.Select(q => q.Prompt).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(session.Count, session.Select(q => q.RelatedId).Distinct().Count());
            foreach (var q in session)
            {
                Assert.Equal(4, q.Options.Count);
                Assert.Equal(4, q.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
                Assert.InRange(q.CorrectIndex, 0, 3);
            }
        }
    }

    [Fact]
    public void PickTargetWordAndBlankWordHandleRealCollocations()
    {
        Assert.Equal("critical", SpeakingCollocationQuizBuilder.PickTargetWord("Develop critical thinking"));
        Assert.Equal("Develop _____ thinking", SpeakingCollocationQuizBuilder.BlankWord("Develop critical thinking", "critical"));

        Assert.Equal("off", SpeakingCollocationQuizBuilder.PickTargetWord("Get on / get off"));
        Assert.Equal("Get on / get _____", SpeakingCollocationQuizBuilder.BlankWord("Get on / get off", "off"));

        Assert.Equal("", SpeakingCollocationQuizBuilder.PickTargetWord(""));
        Assert.Equal("", SpeakingCollocationQuizBuilder.PickTargetWord("single"));
        Assert.Equal("", SpeakingCollocationQuizBuilder.BlankWord("Develop critical thinking", ""));
        Assert.Equal("", SpeakingCollocationQuizBuilder.BlankWord("", "critical"));
        Assert.Equal("", SpeakingCollocationQuizBuilder.BlankWord("Develop critical thinking", "missing"));
    }

    [Fact]
    public void HandlesEmptyOrTooSmallDataGracefully()
    {
        var empty = new SpeakingCollocationData();
        Assert.Empty(SpeakingCollocationQuizBuilder.BuildSession(empty, 10, new Random(1)));

        var tiny = new SpeakingCollocationData
        {
            Items = new()
            {
                new SpeakingCollocationItem { Id = "col-1", Collocation = "Plant trees", Meaning = "trồng cây", Topic = "Môi trường", Level = "A1-A2" },
                new SpeakingCollocationItem { Id = "col-2", Collocation = "Save water", Meaning = "tiết kiệm nước", Topic = "Môi trường", Level = "A1-A2" }
            }
        };
        Assert.Empty(SpeakingCollocationQuizBuilder.BuildSession(tiny, 10, new Random(1)));
    }

    [Fact]
    public void ZeroOrNegativeCountReturnsEmpty()
    {
        var data = Load();
        Assert.Empty(SpeakingCollocationQuizBuilder.BuildSession(data, 0, new Random(1)));
        Assert.Empty(SpeakingCollocationQuizBuilder.BuildSession(data, -5, new Random(1)));
    }
}
