using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicJsonTest
{
    public static string FindDataPath(string fileName)
    {
        var baseDir = AppContext.BaseDirectory;
        var dir = new DirectoryInfo(baseDir);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "wwwroot", "sample-data", fileName);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }

        var currentDir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (currentDir != null)
        {
            var candidate = Path.Combine(currentDir.FullName, "wwwroot", "sample-data", fileName);
            if (File.Exists(candidate)) return candidate;
            currentDir = currentDir.Parent;
        }

        return Path.GetFullPath(Path.Combine("wwwroot", "sample-data", fileName));
    }

    private static ToeicData LoadToeicData()
    {
        var path = FindDataPath("toeic.vi.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var json = File.ReadAllText(path);
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var data = JsonSerializer.Deserialize<ToeicData>(json, options);
        Assert.NotNull(data);
        return data;
    }

    [Fact]
    public void EnglishAndVietnameseDataShareSameStructure()
    {
        var vi = LoadToeicData();
        var en = JsonSerializer.Deserialize<ToeicData>(
            File.ReadAllText(FindDataPath("toeic.en.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        Assert.NotNull(en);

        Assert.Equal(vi.VocabCategories.Count, en.VocabCategories.Count);
        Assert.Equal(vi.ExamParts.Count, en.ExamParts.Count);
        Assert.Equal(vi.TimeTimeline.Count, en.TimeTimeline.Count);
        Assert.Equal(vi.GrammarTopics.Count, en.GrammarTopics.Count);
        Assert.Equal(vi.Traps.Count, en.Traps.Count);
        Assert.Equal(vi.SpeakingPrompts.Count, en.SpeakingPrompts.Count);
        Assert.Equal(vi.WritingTemplates.Count, en.WritingTemplates.Count);
        for (int c = 0; c < vi.VocabCategories.Count; c++)
        {
            Assert.Equal(vi.VocabCategories[c].Id, en.VocabCategories[c].Id);
            Assert.Equal(vi.VocabCategories[c].Items.Count, en.VocabCategories[c].Items.Count);
            for (int i = 0; i < vi.VocabCategories[c].Items.Count; i++)
                Assert.Equal(vi.VocabCategories[c].Items[i].En, en.VocabCategories[c].Items[i].En);
        }
    }

    [Fact]
    public void EnglishDataHasNoVietnameseText()
    {
        var raw = File.ReadAllText(FindDataPath("toeic.en.json"));
        var viChars = new Regex("[ăđơưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ]", RegexOptions.IgnoreCase);
        var leaks = Regex.Matches(raw, "\"((?:[^\"\\\\]|\\\\.)*)\"")
            .Select(m => m.Groups[1].Value)
            .Where(s => viChars.IsMatch(s))
            .ToList();
        Assert.True(leaks.Count == 0, $"Vietnamese text left in English data: {string.Join(" | ", leaks.Take(5))}");
    }
    [Fact]
    public void TestToeicJsonDeserialization()
    {
        var data = LoadToeicData();
        Assert.NotEmpty(data.VocabCategories);
        Assert.NotEmpty(data.ConfusingWords);
        Assert.NotEmpty(data.PhrasalVerbs);
        Assert.NotEmpty(data.Paraphrases);
    }

    [Fact]
    public void TestVocabCategoriesCountAndItemsPerCategory()
    {
        var data = LoadToeicData();
        Assert.Equal(42, data.VocabCategories.Count);

        foreach (var category in data.VocabCategories)
        {
            Assert.False(string.IsNullOrWhiteSpace(category.Id), "Category ID must not be empty");
            Assert.False(string.IsNullOrWhiteSpace(category.Name), $"Category {category.Id} Name must not be empty");
            // Merged categories have 100 items; standard categories have 50
            Assert.True(category.Items.Count == 50 || category.Items.Count == 100,
                $"Category {category.Id} has {category.Items.Count} items, expected 50 or 100");
        }
    }

    [Fact]
    public void TestAllWordsHaveRequiredFieldsAndNoUntrimmedWhitespace()
    {
        var data = LoadToeicData();

        foreach (var category in data.VocabCategories)
        {
            foreach (var item in category.Items)
            {
                Assert.False(string.IsNullOrWhiteSpace(item.En), $"{category.Id}: En must not be empty");
                Assert.Equal(item.En.Trim(), item.En);

                Assert.False(string.IsNullOrWhiteSpace(item.Pos), $"{category.Id}: {item.En} Pos must not be empty");
                Assert.Equal(item.Pos.Trim(), item.Pos);

                Assert.False(string.IsNullOrWhiteSpace(item.Ipa), $"{category.Id}: {item.En} Ipa must not be empty");
                Assert.Equal(item.Ipa.Trim(), item.Ipa);
                Assert.Matches(@"^/.+/$", item.Ipa);

                Assert.False(string.IsNullOrWhiteSpace(item.Vi), $"{category.Id}: {item.En} Vi must not be empty");
                Assert.Equal(item.Vi.Trim(), item.Vi);

                Assert.False(string.IsNullOrWhiteSpace(item.Collocation), $"{category.Id}: {item.En} Collocation must not be empty");
                Assert.Equal(item.Collocation.Trim(), item.Collocation);

                Assert.False(string.IsNullOrWhiteSpace(item.Example), $"{category.Id}: {item.En} Example must not be empty");
                Assert.Equal(item.Example.Trim(), item.Example);
            }
        }
    }

    [Fact]
    public void TestNoDuplicateWordsWithinSameCategory()
    {
        var data = LoadToeicData();

        foreach (var category in data.VocabCategories)
        {
            var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var item in category.Items)
            {
                var en = item.En.Trim();
                Assert.True(seen.Add(en), $"Duplicate word '{en}' found in category {category.Id}");
            }
        }
    }

    [Fact]
    public void TestNoDuplicateVietnameseMeaningsWithinSameCategory()
    {
        var data = LoadToeicData();

        foreach (var category in data.VocabCategories)
        {
            var seenVi = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var item in category.Items)
            {
                var vi = item.Vi.Trim();
                Assert.True(seenVi.Add(vi), $"Duplicate Vietnamese translation '{vi}' for word '{item.En}' in category {category.Id}");
            }
        }
    }

    [Fact]
    public void TestNoForeignLeakedCharactersInVietnamese()
    {
        var data = LoadToeicData();
        var cjkOrCyrillicRegex = new Regex(@"[\p{IsCJKUnifiedIdeographs}\p{IsCyrillic}]", RegexOptions.Compiled);

        foreach (var category in data.VocabCategories)
        {
            foreach (var item in category.Items)
            {
                Assert.DoesNotMatch(cjkOrCyrillicRegex, item.Vi);
            }
        }
    }

    [Fact]
    public void TestAllWordsHaveWordFamily()
    {
        var data = LoadToeicData();

        foreach (var category in data.VocabCategories)
        {
            foreach (var item in category.Items)
            {
                Assert.NotNull(item.WordFamily);
                var hasAnySlot = !string.IsNullOrWhiteSpace(item.WordFamily.V) ||
                                 !string.IsNullOrWhiteSpace(item.WordFamily.N) ||
                                 !string.IsNullOrWhiteSpace(item.WordFamily.Adj) ||
                                 !string.IsNullOrWhiteSpace(item.WordFamily.Adv);
                Assert.True(hasAnySlot, $"{category.Id}: {item.En} must have at least one wordFamily slot");
            }
        }
    }

    [Fact]
    public void TestNoDuplicateWordsAcrossAllCategories()
    {
        var data = LoadToeicData();
        var seenGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var category in data.VocabCategories)
        {
            foreach (var item in category.Items)
            {
                var en = item.En.Trim();
                Assert.False(
                    seenGlobal.TryGetValue(en, out var firstCat),
                    $"Duplicate word '{en}' found in '{category.Id}' (already present in '{firstCat}')");
                seenGlobal[en] = category.Id;
            }
        }

        Assert.Equal(2300, seenGlobal.Count);
    }

    private static string NormKey(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]", "");

    [Fact]
    public void TestNoNearDuplicateWordsAcrossCategories()
    {
        var data = LoadToeicData();
        var seen = new Dictionary<string, string>();
        foreach (var cat in data.VocabCategories.Where(c => c.Id != "cat-confusable"))
            foreach (var item in cat.Items)
            {
                var key = NormKey(item.En);
                Assert.False(seen.TryGetValue(key, out var first), $"Near-duplicate '{item.En}' in {cat.Id} (already '{first}')");
                seen[key] = $"{cat.Id}:{item.En}";
            }
    }

    [Fact]
    public void TestNoDuplicateExamples()
    {
        var data = LoadToeicData();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in data.VocabCategories.SelectMany(c => c.Items))
            Assert.True(seen.Add(item.Example), $"Duplicate example sentence: {item.Example}");
    }

    [Fact]
    public void TestWordFamilyHasNoTruncatedOrEmptyEntries()
    {
        var data = LoadToeicData();
        var truncated = new Regex(@"\s[a-z]$", RegexOptions.IgnoreCase);
        foreach (var item in data.VocabCategories.SelectMany(c => c.Items))
            foreach (var slot in new[] { item.WordFamily!.N, item.WordFamily.V, item.WordFamily.Adj, item.WordFamily.Adv })
            {
                if (slot == null) continue;
                Assert.False(string.IsNullOrWhiteSpace(slot), $"{item.En}: empty wordFamily slot (use null)");
                foreach (var part in slot.Split(','))
                    Assert.False(truncated.IsMatch(part.Trim()), $"{item.En}: truncated wordFamily entry '{part.Trim()}'");
            }
    }

    [Theory]
    [InlineData("toeic.vi.json")]
    [InlineData("toeic.en.json")]
    public void TestNoDuplicateSegmentsInMeaning(string file)
    {
        var data = JsonSerializer.Deserialize<ToeicData>(File.ReadAllText(FindDataPath(file)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        foreach (var cat in data.VocabCategories.Where(c => c.Id != "cat-confusable"))
            foreach (var item in cat.Items)
            {
                var segs = item.Vi.Split(';').Select(s => s.Trim().ToLowerInvariant()).ToList();
                Assert.True(segs.Distinct().Count() == segs.Count, $"{file}: duplicate meaning segment in '{item.En}'");
            }
    }

    [Fact]
    public void TestEnglishMeaningIsNotCircular()
    {
        var en = JsonSerializer.Deserialize<ToeicData>(File.ReadAllText(FindDataPath("toeic.en.json")),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        foreach (var cat in en.VocabCategories.Where(c => c.Id != "cat-confusable"))
            foreach (var item in cat.Items)
            {
                var first = item.Vi.Split(';')[0].Trim().ToLowerInvariant();
                var head = item.En.ToLowerInvariant();
                Assert.False(first == head || first == "to " + head, $"Circular English meaning for '{item.En}': {item.Vi}");
            }
    }

    [Fact]
    public void TestMustKnowFlagIsSelective()
    {
        var items = LoadToeicData().VocabCategories.SelectMany(c => c.Items).ToList();
        var ratio = (double)items.Count(i => i.IsMustKnow) / items.Count;
        Assert.InRange(ratio, 0.30, 0.55);
    }

    [Fact]
    public void TestPartOfSpeechIsBalanced()
    {
        var items = LoadToeicData().VocabCategories.SelectMany(c => c.Items).ToList();
        Assert.True(items.Count(i => i.Pos == "adv") >= 60, "Too few adverbs");
        Assert.True(items.Count(i => i.Pos == "adj") >= 200, "Too few adjectives");
        Assert.True(items.Count(i => i.Pos == "v") >= 300, "Too few verbs");
    }

    [Fact]
    public void TestUnusedModulesRemovedFromBothLanguages()
    {
        foreach (var file in new[] { "toeic.vi.json", "toeic.en.json" })
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(FindDataPath(file)));
            Assert.False(doc.RootElement.TryGetProperty("modules", out _), $"{file} should not contain unused 'modules'");
        }
    }

    [Fact]
    public void TestExamPartsTotal200Questions()
    {
        var data = LoadToeicData();
        Assert.Equal(7, data.ExamParts.Count);
        Assert.Equal(200, data.ExamParts.Sum(p => p.QuestionsCount));
        Assert.Equal(8, data.TimeTimeline.Count);
    }

    [Theory]
    [InlineData("toeic.vi.json")]
    [InlineData("toeic.en.json")]
    public void TestGrammarTopicsHaveValidMiniQuizzes(string file)
    {
        var data = JsonSerializer.Deserialize<ToeicData>(File.ReadAllText(FindDataPath(file)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        Assert.Equal(12, data.GrammarTopics.Count);
        foreach (var topic in data.GrammarTopics)
        {
            Assert.False(string.IsNullOrWhiteSpace(topic.Id));
            Assert.NotEmpty(topic.MiniQuiz);
            foreach (var q in topic.MiniQuiz)
            {
                Assert.False(string.IsNullOrWhiteSpace(q.Question));
                Assert.True(q.Options.Count >= 2);
                Assert.InRange(q.CorrectIndex, 0, q.Options.Count - 1);
                Assert.False(string.IsNullOrWhiteSpace(q.Explanation));
            }
        }
    }

    [Fact]
    public void TestTrapsMatchFilterParts()
    {
        var validParts = new HashSet<string> { "Part 1", "Part 2", "Part 3 & 4", "Part 5", "Part 6", "Part 7" };
        var data = LoadToeicData();
        Assert.Equal(10, data.Traps.Count);
        foreach (var trap in data.Traps)
        {
            Assert.Contains(trap.Part, validParts);
            Assert.False(string.IsNullOrWhiteSpace(trap.TrapChoice));
            Assert.False(string.IsNullOrWhiteSpace(trap.CorrectChoice));
        }
    }

    [Theory]
    [InlineData("toeic.vi.json")]
    [InlineData("toeic.en.json")]
    public void TestWritingAndSpeakingTemplatesAreConsistent(string file)
    {
        var data = JsonSerializer.Deserialize<ToeicData>(File.ReadAllText(FindDataPath(file)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var email = Assert.Single(data.WritingTemplates, w => w.Id == "wri-task2-email");
        Assert.DoesNotContain("CARE15", string.Join(' ', email.StructureBlueprint));
        Assert.Contains("SAVE15", email.SampleFullResponse);

        var essay = Assert.Single(data.WritingTemplates, w => w.Id == "wri-task3-essay");
        var wordCount = essay.SampleFullResponse.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        Assert.True(wordCount >= 300, $"{file}: Task 3 sample essay has {wordCount} words, expected >= 300");

        var spkIds = new HashSet<string>();
        foreach (var spk in data.SpeakingPrompts)
        {
            Assert.True(spkIds.Add(spk.Id), $"{file}: duplicate speaking prompt id {spk.Id}");
            Assert.True(spk.TimePrepSeconds > 0);
            Assert.True(spk.TimeResponseSeconds > 0);
            Assert.False(string.IsNullOrWhiteSpace(spk.SampleAnswer));
        }
    }
}