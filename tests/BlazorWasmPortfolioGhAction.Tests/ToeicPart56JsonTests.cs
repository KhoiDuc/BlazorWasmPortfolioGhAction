using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicPart56JsonTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static ToeicPart56Data Load(string lang)
    {
        var path = ToeicJsonTest.FindDataPath($"toeic-part56.{lang}.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var data = JsonSerializer.Deserialize<ToeicPart56Data>(File.ReadAllText(path), Options);
        Assert.NotNull(data);
        return data!;
    }

    [Fact]
    public void VietnameseAndEnglishDataShareSameStructure()
    {
        var vi = Load("vi");
        var en = Load("en");

        Assert.Equal(vi.WordGroups.Count, en.WordGroups.Count);
        Assert.Equal(vi.CommonPhrases.Count, en.CommonPhrases.Count);
        Assert.Equal(78, vi.WordGroups.Count);
        Assert.Equal(36, vi.CommonPhrases.Count);

        for (var i = 0; i < vi.WordGroups.Count; i++)
        {
            var a = vi.WordGroups[i];
            var b = en.WordGroups[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Base, b.Base);
            Assert.Equal(a.Family.Count, b.Family.Count);
            Assert.Equal(a.Collocations.Count, b.Collocations.Count);
            Assert.Equal(a.Examples.Count, b.Examples.Count);
            for (var f = 0; f < a.Family.Count; f++)
            {
                Assert.Equal(a.Family[f].Form, b.Family[f].Form);
                Assert.Equal(a.Family[f].Pos, b.Family[f].Pos);
            }
            for (var c = 0; c < a.Collocations.Count; c++)
            {
                Assert.Equal(a.Collocations[c].En, b.Collocations[c].En);
                Assert.Equal(a.Collocations[c].Cloze, b.Collocations[c].Cloze);
                Assert.Equal(a.Collocations[c].Answer, b.Collocations[c].Answer);
            }
        }

        for (var i = 0; i < vi.CommonPhrases.Count; i++)
        {
            var a = vi.CommonPhrases[i];
            var b = en.CommonPhrases[i];
            Assert.Equal(a.Id, b.Id);
            Assert.Equal(a.Number, b.Number);
            Assert.Equal(a.En, b.En);
            Assert.Equal(a.Variants, b.Variants);
            Assert.Equal(a.Synonyms, b.Synonyms);
            Assert.Equal(a.Cloze, b.Cloze);
            Assert.Equal(a.Answer, b.Answer);
        }
    }

    [Fact]
    public void IdsAreUniqueAndStablePrefixes()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            var ids = data.WordGroups.Select(g => g.Id).Concat(data.CommonPhrases.Select(p => p.Id)).ToList();
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(data.WordGroups, g => Assert.StartsWith("p56-", g.Id));
            Assert.All(data.CommonPhrases, p => Assert.StartsWith("cp-", p.Id));
        }
    }

    [Fact]
    public void CommonPhrasesAreNumberedOneToThirtySixWithoutGaps()
    {
        var data = Load("vi");
        var numbers = data.CommonPhrases.Select(p => p.Number).OrderBy(n => n).ToList();
        Assert.Equal(Enumerable.Range(1, 36).ToList(), numbers);
    }

    [Fact]
    public void RequiredFieldsAreFilledForBothLanguages()
    {
        foreach (var lang in new[] { "vi", "en" })
        {
            var data = Load(lang);
            foreach (var g in data.WordGroups)
            {
                Assert.False(string.IsNullOrWhiteSpace(g.Base), $"{lang} {g.Id} base");
                Assert.False(string.IsNullOrWhiteSpace(g.Pos), $"{lang} {g.Id} pos");
                Assert.False(string.IsNullOrWhiteSpace(g.Meaning), $"{lang} {g.Id} meaning");
                Assert.True(g.Family.Count > 0 || g.Collocations.Count > 0 || g.Examples.Count > 0,
                    $"{lang} {g.Id} should have family, collocations or examples");
                foreach (var f in g.Family)
                {
                    Assert.False(string.IsNullOrWhiteSpace(f.Form), $"{lang} {g.Id} family form");
                    Assert.False(string.IsNullOrWhiteSpace(f.Pos), $"{lang} {g.Id} family pos");
                    Assert.False(string.IsNullOrWhiteSpace(f.Meaning), $"{lang} {g.Id} family meaning");
                }
                foreach (var c in g.Collocations)
                {
                    Assert.False(string.IsNullOrWhiteSpace(c.En), $"{lang} {g.Id} collocation en");
                    Assert.False(string.IsNullOrWhiteSpace(c.Vi), $"{lang} {g.Id} collocation vi");
                }
                foreach (var e in g.Examples)
                {
                    Assert.False(string.IsNullOrWhiteSpace(e.En), $"{lang} {g.Id} example en");
                    Assert.False(string.IsNullOrWhiteSpace(e.Vi), $"{lang} {g.Id} example vi");
                }
            }
            foreach (var p in data.CommonPhrases)
            {
                Assert.False(string.IsNullOrWhiteSpace(p.En), $"{lang} {p.Id} en");
                Assert.False(string.IsNullOrWhiteSpace(p.Vi), $"{lang} {p.Id} vi");
            }
        }
    }

    [Fact]
    public void ClozesAreWellFormedAndMatchTheirAnswer()
    {
        var data = Load("vi");
        var clozes = new List<(string Id, string En, string? Cloze, string? Answer)>();

        foreach (var p in data.CommonPhrases)
            clozes.Add((p.Id, p.En, p.Cloze, p.Answer));
        foreach (var g in data.WordGroups)
            foreach (var c in g.Collocations)
                clozes.Add((g.Id, c.En, c.Cloze, c.Answer));

        var filled = clozes.Where(c => !string.IsNullOrWhiteSpace(c.Cloze) || !string.IsNullOrWhiteSpace(c.Answer)).ToList();
        Assert.True(filled.Count >= 20, $"Expected at least 20 cloze entries, found {filled.Count}");

        foreach (var (id, en, cloze, answer) in filled)
        {
            Assert.False(string.IsNullOrWhiteSpace(cloze), $"{id} cloze is blank");
            Assert.False(string.IsNullOrWhiteSpace(answer), $"{id} answer is blank");
            Assert.Contains("___", cloze);
            Assert.Contains(answer!.Trim(), en, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void EnglishDataHasNoVietnameseText()
    {
        var raw = File.ReadAllText(ToeicJsonTest.FindDataPath("toeic-part56.en.json"));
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
        Assert.Contains(data.WordGroups, g => viChars.IsMatch(g.Meaning));
        Assert.Contains(data.CommonPhrases, p => viChars.IsMatch(p.Vi));
    }
}
