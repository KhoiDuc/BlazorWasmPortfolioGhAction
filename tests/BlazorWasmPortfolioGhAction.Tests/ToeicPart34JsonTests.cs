using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicPart34JsonTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static ToeicPart34Data Load(string lang)
    {
        var path = ToeicJsonTest.FindDataPath($"toeic-part34.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var data = JsonSerializer.Deserialize<ToeicPart34Data>(File.ReadAllText(path), Options);
        Assert.NotNull(data);
        return data!;
    }

    [Fact]
    public void VietnameseAndEnglishDataShareSameStructure()
    {
        var vi = Load("vi");
        var en = Load("en");

        Assert.Equal(172, vi.Items.Count);
        Assert.Equal(vi.Items.Count, en.Items.Count);

        for (var i = 0; i < vi.Items.Count; i++)
        {
            var a = vi.Items[i];
            var b = en.Items[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Number, b.Number);
            Assert.Equal(a.Original, b.Original);
            Assert.Equal(a.Paraphrase, b.Paraphrase);
        }
    }

    [Fact]
    public void IdsAndNumbersAreUniqueAndPreserveHandoutOrder()
    {
        var expectedNumbers = Enumerable.Range(1, 62).Concat(Enumerable.Range(80, 110)).ToList();
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var ids = data.Items.Select(i => i.Id).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(data.Items, i => Assert.StartsWith("p34-", i.Id));
            Assert.Equal(expectedNumbers, data.Items.Select(i => i.Number).ToList());
        }
    }

    [Fact]
    public void OriginalsAndParaphrasesAreUniqueWithinEachLanguage()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var originals = data.Items.Select(i => i.Original.Trim().ToLowerInvariant()).ToList();
            var paraphrases = data.Items.Select(i => i.Paraphrase.Trim().ToLowerInvariant()).ToList();
            var meanings = data.Items.Select(i => i.Vi.Trim().ToLowerInvariant()).ToList();

            Assert.Equal(originals.Count, originals.Distinct().Count());
            Assert.Equal(paraphrases.Count, paraphrases.Distinct().Count());
            Assert.Equal(meanings.Count, meanings.Distinct().Count());
        }
    }

    [Fact]
    public void RequiredFieldsAreFilledForBothLanguages()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            Assert.False(string.IsNullOrWhiteSpace(data.Title));
            Assert.Equal("paraphrasing-part-3-4", data.Source);
            foreach (var item in data.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.Id), $"{lang} {item.Number} id");
                Assert.True(item.Number > 0, $"{lang} {item.Id} number");
                Assert.False(string.IsNullOrWhiteSpace(item.Original), $"{lang} {item.Id} original");
                Assert.False(string.IsNullOrWhiteSpace(item.Paraphrase), $"{lang} {item.Id} paraphrase");
                Assert.False(string.IsNullOrWhiteSpace(item.Vi), $"{lang} {item.Id} meaning");
                Assert.NotEqual(item.Original.Trim(), item.Paraphrase.Trim());
            }
        }
    }

    [Fact]
    public void EnglishDataHasNoVietnameseText()
    {
        var raw = File.ReadAllText(ToeicJsonTest.FindDataPath("toeic-part34.en.json"));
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
    public void VietnameseDataActuallyContainsVietnameseText()
    {
        var data = Load("vi");
        var viChars = new Regex(@"[ăâđêôơưáàảãạấầẩẫậắằẳẵặéèẻẽẹếềểễệíìỉĩịóòỏõọốồổỗộớờởỡợúùủũụứừửữựýỳỷỹỵ]", RegexOptions.IgnoreCase);
        Assert.True(data.Items.Count(i => viChars.IsMatch(i.Vi)) > 150);
    }
}
