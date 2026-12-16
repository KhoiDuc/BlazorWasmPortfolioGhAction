using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

public enum MockQuestionKind
{
    WordForm,
    Grammar
}

public sealed class MockQuestion
{
    public string Id { get; set; } = "";
    public MockQuestionKind Kind { get; set; }
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string Explanation { get; set; } = "";
    public string? RelatedWord { get; set; }
    public List<string> FamilyForms { get; set; } = new();
}

/// <summary>
/// Builds a TOEIC Reading-style mock test from the bundled grammar mini-quiz and
/// generated Part-5 word-form questions. Pure apart from the injected Random.
/// </summary>
public static class ToeicMockTestBuilder
{
    public const int DefaultQuestionCount = 100;
    public const int DefaultDurationMinutes = 75;

    public static List<MockQuestion> Build(ToeicData data, int count, Random rng)
    {
        var questions = new List<MockQuestion>();
        var seenPrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1) Grammar mini-quiz questions (real questions shipped in toeic.json).
        var grammar = data.GrammarTopics
            .SelectMany(topic => topic.MiniQuiz.Select((q, index) => new MockQuestion
            {
                Id = $"grammar-{topic.Id}-{index}",
                Kind = MockQuestionKind.Grammar,
                Prompt = q.Question,
                Options = q.Options.ToList(),
                CorrectIndex = q.CorrectIndex,
                Explanation = q.Explanation
            }))
            .OrderBy(_ => rng.Next())
            .ToList();

        foreach (var q in grammar)
        {
            if (questions.Count >= count) break;
            if (string.IsNullOrWhiteSpace(q.Prompt) || q.Options.Count < 2) continue;
            if (!seenPrompts.Add(Normalize(q.Prompt))) continue;
            questions.Add(q);
        }

        // 2) Fill the rest with Part-5 word-form questions generated from the vocab pool.
        var pool = data.VocabCategories.SelectMany(c => c.Items).ToList();
        var attempts = 0;
        var maxAttempts = Math.Max(400, count * 20);
        while (questions.Count < count && pool.Count > 0 && attempts < maxAttempts)
        {
            attempts++;
            var built = ToeicQuizBuilder.Build(pool, rng);
            if (built is null) break;

            var prompt = built.MaskedExample;
            if (string.IsNullOrWhiteSpace(prompt) || !seenPrompts.Add(Normalize(prompt))) continue;

            var options = ToeicQuizBuilder.Options(built, pool, rng);
            var correct = options.FindIndex(o => o.Equals(built.Answer, StringComparison.OrdinalIgnoreCase));
            if (correct < 0) continue;

            questions.Add(new MockQuestion
            {
                Id = $"wordform-{questions.Count}-{built.Word.En}",
                Kind = MockQuestionKind.WordForm,
                Prompt = prompt,
                Options = options,
                CorrectIndex = correct,
                Explanation = $"{built.Word.En} ({built.Word.Pos}) — {built.Word.Vi}. {built.Word.Collocation}".Trim(),
                RelatedWord = built.Word.En,
                FamilyForms = ToeicQuizBuilder.FamilyForms(built.Word)
            });
        }

        // Shuffle deterministic with the supplied rng so math/grammar questions are mixed.
        for (var i = questions.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (questions[i], questions[j]) = (questions[j], questions[i]);
        }

        return questions;
    }

    private static string Normalize(string text) =>
        string.Join(' ', text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
