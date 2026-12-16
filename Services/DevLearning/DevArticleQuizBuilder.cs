using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.DevLearning;

public sealed class DevQuizQuestion
{
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string CorrectHeading { get; set; } = "";
}

/// <summary>
/// Builds a short "which section is this excerpt from?" comprehension quiz from an article's
/// own sections. Pure: no I/O, deterministic for a given Random.
/// </summary>
public static class DevArticleQuizBuilder
{
    public static List<DevQuizQuestion> Build(DevArticle article, Random rng, int maxQuestions = 3)
    {
        var result = new List<DevQuizQuestion>();
        if (article.Sections is null || article.Sections.Count < 2) return result;

        var headings = article.Sections.Select((s, i) => new
        {
            Index = i,
            Title = string.IsNullOrWhiteSpace(s.HeadingVi) ? s.Heading : s.HeadingVi,
            TitleEn = s.Heading
        }).Where(h => !string.IsNullOrWhiteSpace(h.Title)).ToList();

        if (headings.Count < 2) return result;

        var candidates = new List<(int SectionIndex, string Excerpt, string Heading)>();
        foreach (var heading in headings)
        {
            var section = article.Sections[heading.Index];
            var paragraph = section.ParagraphsVi?.FirstOrDefault(IsUsable) ?? section.Paragraphs?.FirstOrDefault(IsUsable);
            if (paragraph is null) continue;
            candidates.Add((heading.Index, Excerpt(paragraph), heading.Title));
        }

        foreach (var candidate in candidates.OrderBy(_ => rng.Next()).Take(maxQuestions))
        {
            var distractorTitles = headings
                .Where(h => h.Index != candidate.SectionIndex)
                .Select(h => h.Title)
                .Distinct()
                .OrderBy(_ => rng.Next())
                .Take(3)
                .ToList();

            var options = distractorTitles;
            options.Insert(rng.Next(options.Count + 1), candidate.Heading);

            result.Add(new DevQuizQuestion
            {
                Prompt = candidate.Excerpt,
                Options = options,
                CorrectIndex = options.IndexOf(candidate.Heading),
                CorrectHeading = candidate.Heading
            });
        }

        return result;
    }

    private static bool IsUsable(string? paragraph) =>
        !string.IsNullOrWhiteSpace(paragraph) && paragraph.Trim().Length >= 40;

    private static string Excerpt(string paragraph)
    {
        var text = paragraph.Trim().Replace("\r", " ").Replace("\n", " ");
        while (text.Contains("  ")) text = text.Replace("  ", " ");
        return text.Length <= 180 ? text : text[..177].TrimEnd() + "...";
    }
}
