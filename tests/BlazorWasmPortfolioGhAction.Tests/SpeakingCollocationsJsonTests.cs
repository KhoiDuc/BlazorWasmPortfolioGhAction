using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class SpeakingCollocationsJsonTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };
    private static readonly HashSet<string> Levels = new() { "A1-A2", "B1-B2", "C1-C2" };

    private static SpeakingCollocationData Load(string lang)
    {
        var path = ToeicJsonTest.FindDataPath($"speaking-collocations.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var data = JsonSerializer.Deserialize<SpeakingCollocationData>(File.ReadAllText(path), Options);
        Assert.NotNull(data);
        return data!;
    }

    [Fact]
    public void VietnameseAndEnglishDataShareSameStructure()
    {
        var vi = Load("vi");
        var en = Load("en");

        Assert.Equal(1000, vi.Items.Count);
        Assert.Equal(vi.Items.Count, en.Items.Count);
        Assert.Equal(20, vi.Topics.Count);
        Assert.Equal(vi.Topics.Count, en.Topics.Count);

        for (var i = 0; i < vi.Topics.Count; i++)
        {
            Assert.Equal(vi.Topics[i].Id, en.Topics[i].Id);
            Assert.Equal(vi.Topics[i].Number, en.Topics[i].Number);
            Assert.Equal(vi.Topics[i].Count, en.Topics[i].Count);
        }

        for (var i = 0; i < vi.Items.Count; i++)
        {
            var a = vi.Items[i];
            var b = en.Items[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Number, b.Number);
            Assert.Equal(a.TopicId, b.TopicId);
            Assert.Equal(a.TopicNumber, b.TopicNumber);
            Assert.Equal(a.Level, b.Level);
            Assert.Equal(a.Collocation, b.Collocation);
        }
    }

    [Fact]
    public void IdsAndNumbersFollowHandoutOrder()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.Equal(Enumerable.Range(1, 1000).ToList(), data.Items.Select(i => i.Number).ToList());
            Assert.Equal(Enumerable.Range(1, 1000).Select(n => $"col-{n:0000}").ToList(), data.Items.Select(i => i.Id).ToList());
            Assert.Equal(
                Enumerable.Range(1, 20).Select(n => $"topic-{n:00}").ToList(),
                data.Topics.Select(t => t.Id).ToList());
        }
    }

    [Fact]
    public void TopicsCoverAllItemsAndLevels()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.Equal(20, data.Topics.Count);
            Assert.Equal(1000, data.Topics.Sum(t => t.Count));

            var byTopic = data.Items.GroupBy(i => i.TopicId).ToDictionary(g => g.Key, g => g.ToList());
            Assert.Equal(data.Topics.Count, byTopic.Count);

            foreach (var topic in data.Topics)
            {
                Assert.True(byTopic.TryGetValue(topic.Id, out var items), $"{lang} missing items for {topic.Id}");
                Assert.Equal(topic.Count, items!.Count);
                Assert.All(items, i => Assert.Equal(topic.Number, i.TopicNumber));
                Assert.All(items, i => Assert.Equal(topic.Name, i.Topic));

                // Every topic in the source handout has basic, intermediate and advanced groups.
                var levels = items.Select(i => i.Level).Distinct().ToList();
                Assert.Equal(3, levels.Count);
                Assert.All(levels, lv => Assert.Contains(lv, Levels));
            }
        }
    }

    [Fact]
    public void RequiredFieldsAreFilledAndUnique()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.False(string.IsNullOrWhiteSpace(data.Title));
            Assert.Equal("1000-collocations-langgo", data.Source);

            Assert.Equal(1000, data.Items.Select(i => i.Id).Distinct().Count());
            Assert.Equal(1000, data.Items.Select(i => i.Number).Distinct().Count());

            foreach (var item in data.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id), $"{lang} {item.Number} id");
                Assert.False(string.IsNullOrWhiteSpace(item.TopicId), $"{lang} {item.Id} topicId");
                Assert.False(string.IsNullOrWhiteSpace(item.Topic), $"{lang} {item.Id} topic");
                Assert.False(string.IsNullOrWhiteSpace(item.Level), $"{lang} {item.Id} level");
                Assert.False(string.IsNullOrWhiteSpace(item.Collocation), $"{lang} {item.Id} collocation");
                Assert.False(string.IsNullOrWhiteSpace(item.Meaning), $"{lang} {item.Id} meaning");
                Assert.Contains(item.Level, Levels);
                Assert.InRange(item.TopicNumber, 1, 20);
            }

            // Within each topic collocations must not repeat.
            foreach (var group in data.Items.GroupBy(i => i.TopicId))
            {
                var keys = group.Select(i => i.Collocation.Trim().ToLowerInvariant()).ToList();
                Assert.Equal(keys.Count, keys.Distinct().Count());
            }
        }
    }

    [Fact]
    public void EnglishDataHasNoVietnameseText()
    {
        var raw = File.ReadAllText(ToeicJsonTest.FindDataPath("speaking-collocations.en.json"));
        var viChars = new Regex(
            @"[\u00C0-\u00C3\u00C8-\u00CA\u00CC-\u00CD\u00D2-\u00D5\u00D9-\u00DA\u00DD\u00E0-\u00E3\u00E8-\u00EA\u00EC-\u00ED\u00F2-\u00F5\u00F9-\u00FA\u00FD\u0102\u0103\u0110\u0111\u0128\u0129\u0168\u0169\u01A0\u01A1\u01AF\u01B0\u1EA0-\u1EF9\u0300-\u036F]");
        var leaks = Regex.Matches(raw, "\"((?:[^\"\\\\]|\\\\.)*)\"")
            .Select(m => m.Groups[1].Value)
            .Where(s => viChars.IsMatch(s))
            .Distinct()
            .ToList();
        Assert.True(leaks.Count == 0, $"Vietnamese text left in English data: {string.Join(" | ", leaks.Take(8))}");
    }

    [Fact]
    public void VietnameseDataActuallyContainsVietnameseMeanings()
    {
        var data = Load("vi");
        var viChars = new Regex(@"[ăâđêôơưáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ]", RegexOptions.IgnoreCase);
        var withVietnamese = data.Items.Count(i => viChars.IsMatch(i.Meaning));
        Assert.True(withVietnamese >= 900, $"Only {withVietnamese}/1000 Vietnamese meanings contain Vietnamese characters.");
    }
}
