using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class SpeakingIdiomsJsonTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static SpeakingIdiomData Load(string lang)
    {
        var path = ToeicJsonTest.FindDataPath($"speaking-idioms.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var data = JsonSerializer.Deserialize<SpeakingIdiomData>(File.ReadAllText(path), Options);
        Assert.NotNull(data);
        return data!;
    }

    [Fact]
    public void VietnameseAndEnglishDataShareSameStructure()
    {
        var vi = Load("vi");
        var en = Load("en");

        Assert.Equal(100, vi.Items.Count);
        Assert.Equal(vi.Items.Count, en.Items.Count);

        for (var i = 0; i < vi.Items.Count; i++)
        {
            var a = vi.Items[i];
            var b = en.Items[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Number, b.Number);
            Assert.Equal(a.Idiom, b.Idiom);
            Assert.Equal(a.Example, b.Example);
            Assert.Equal(a.Highlight, b.Highlight);
        }
    }

    [Fact]
    public void IdsAndNumbersFollowHandoutOrder()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.Equal(100, data.Items.Count);
            Assert.Equal(Enumerable.Range(1, 100).ToList(), data.Items.Select(i => i.Number).ToList());
            Assert.Equal(Enumerable.Range(1, 100).Select(n => $"idiom-{n:000}").ToList(), data.Items.Select(i => i.Id).ToList());
        }
    }

    [Fact]
    public void IdiomsExamplesAndMeaningsAreUnique()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var idioms = data.Items.Select(i => i.Idiom.Trim().ToLowerInvariant()).ToList();
            var examples = data.Items.Select(i => i.Example.Trim().ToLowerInvariant()).ToList();
            var meanings = data.Items.Select(i => i.Meaning.Trim().ToLowerInvariant()).ToList();

            Assert.Equal(idioms.Count, idioms.Distinct().Count());
            Assert.Equal(examples.Count, examples.Distinct().Count());
            Assert.Equal(meanings.Count, meanings.Distinct().Count());
        }
    }

    [Fact]
    public void RequiredFieldsAreFilledAndHighlightAppearsInExample()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.False(string.IsNullOrWhiteSpace(data.Title));
            Assert.Equal("100-idiom-ielts-speaking", data.Source);
            foreach (var item in data.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id), $"{lang} {item.Number} id");
                Assert.False(string.IsNullOrWhiteSpace(item.Idiom), $"{lang} {item.Id} idiom");
                Assert.False(string.IsNullOrWhiteSpace(item.Meaning), $"{lang} {item.Id} meaning");
                Assert.False(string.IsNullOrWhiteSpace(item.Example), $"{lang} {item.Id} example");
                Assert.False(string.IsNullOrWhiteSpace(item.Highlight), $"{lang} {item.Id} highlight");
                Assert.Contains(item.Highlight, item.Example, System.StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void EnglishDataHasNoVietnameseText()
    {
        var raw = File.ReadAllText(ToeicJsonTest.FindDataPath("speaking-idioms.en.json"));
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
        Assert.True(data.Items.Count(i => viChars.IsMatch(i.Meaning)) >= 95);
    }
}
