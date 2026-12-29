using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

public enum Part56QuestionKind
{
    PatternCloze,
    MeaningToPhrase,
    PhraseToMeaning,
    WordForm
}

public sealed class Part56Question
{
    public string Id { get; set; } = "";
    public Part56QuestionKind Kind { get; set; }
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string Explanation { get; set; } = "";
    public string RelatedId { get; set; } = "";
}

/// <summary>
/// Deterministic Part 5–6 quiz generator built only from the curated phrase collection.
/// All randomness comes from the injected <see cref="Random"/> so tests can seed it.
/// </summary>
public static class ToeicPart56QuizBuilder
{
    public const int DefaultSessionSize = 10;

    private static readonly string[] Prepositions =
    {
        "in", "on", "at", "for", "to", "of", "with", "by", "from",
        "under", "until", "upon", "within", "into", "about"
    };

    public static List<Part56Question> BuildSession(ToeicPart56Data data, int count, Random rng)
    {
        var pools = new[]
        {
            BuildPatternCloze(data, rng),
            BuildMeaningToPhrase(data, rng),
            BuildPhraseToMeaning(data, rng),
            BuildWordForm(data, rng)
        };
        foreach (var pool in pools) Shuffle(pool, rng);

        var result = new List<Part56Question>();
        var seenPrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ptr = new int[pools.Length];

        bool added;
        do
        {
            added = false;
            for (var i = 0; i < pools.Length && result.Count < count; i++)
            {
                while (ptr[i] < pools[i].Count)
                {
                    var q = pools[i][ptr[i]++];
                    if (seenPrompts.Add(q.Prompt))
                    {
                        result.Add(q);
                        added = true;
                        break;
                    }
                }
            }
        } while (added && result.Count < count);

        return result;
    }

    private static List<Part56Question> BuildPatternCloze(ToeicPart56Data data, Random rng)
    {
        var items = new List<(string Id, string En, string Meaning, string Cloze, string Answer, string? Note)>();

        foreach (var p in data.CommonPhrases)
        {
            if (!IsCloze(p.Cloze, p.Answer)) continue;
            items.Add((p.Id, p.En, p.Vi, p.Cloze!, p.Answer!.Trim(), p.Note));
        }
        foreach (var g in data.WordGroups)
        {
            foreach (var c in g.Collocations)
            {
                if (!IsCloze(c.Cloze, c.Answer)) continue;
                items.Add((g.Id, c.En, c.Vi, c.Cloze!, c.Answer!.Trim(), g.Note));
            }
        }

        var answers = items.Select(i => i.Answer).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var list = new List<Part56Question>();
        foreach (var it in items)
        {
            var options = new List<string> { it.Answer };
            foreach (var a in answers.OrderBy(_ => rng.Next()))
            {
                if (options.Count >= 4) break;
                AddOption(options, a);
            }
            foreach (var prep in Prepositions.OrderBy(_ => rng.Next()))
            {
                if (options.Count >= 4) break;
                AddOption(options, prep);
            }
            if (options.Count < 4) continue;
            Shuffle(options, rng);

            var explanation = $"{it.En} = {it.Meaning}";
            if (!string.IsNullOrWhiteSpace(it.Note)) explanation += $" · {it.Note}";

            list.Add(new Part56Question
            {
                Id = $"pattern-{it.Id}",
                Kind = Part56QuestionKind.PatternCloze,
                Prompt = $"{it.Cloze}  ({it.Meaning})",
                Options = options,
                CorrectIndex = options.FindIndex(o => o.Equals(it.Answer, StringComparison.OrdinalIgnoreCase)),
                Explanation = explanation,
                RelatedId = it.Id
            });
        }
        return list;
    }

    private static List<Part56Question> BuildMeaningToPhrase(ToeicPart56Data data, Random rng)
    {
        var list = new List<Part56Question>();
        var phrases = data.CommonPhrases.Where(p => !string.IsNullOrWhiteSpace(p.En) && !string.IsNullOrWhiteSpace(p.Vi)).ToList();
        if (phrases.Count < 4) return list;

        foreach (var p in phrases)
        {
            var options = new List<string> { p.En };
            foreach (var other in phrases.Where(x => x.Id != p.Id).OrderBy(_ => rng.Next()))
            {
                if (options.Count >= 4) break;
                AddOption(options, other.En);
            }
            if (options.Count < 4) continue;
            Shuffle(options, rng);

            list.Add(new Part56Question
            {
                Id = $"m2p-{p.Id}",
                Kind = Part56QuestionKind.MeaningToPhrase,
                Prompt = p.Vi,
                Options = options,
                CorrectIndex = options.FindIndex(o => o.Equals(p.En, StringComparison.OrdinalIgnoreCase)),
                Explanation = $"{p.En} = {p.Vi}",
                RelatedId = p.Id
            });
        }
        return list;
    }

    private static List<Part56Question> BuildPhraseToMeaning(ToeicPart56Data data, Random rng)
    {
        var list = new List<Part56Question>();
        var phrases = data.CommonPhrases.Where(p => !string.IsNullOrWhiteSpace(p.En) && !string.IsNullOrWhiteSpace(p.Vi)).ToList();
        if (phrases.Count < 4) return list;

        foreach (var p in phrases)
        {
            var options = new List<string> { p.Vi };
            foreach (var other in phrases.Where(x => x.Id != p.Id).OrderBy(_ => rng.Next()))
            {
                if (options.Count >= 4) break;
                AddOption(options, other.Vi);
            }
            if (options.Count < 4) continue;
            Shuffle(options, rng);

            list.Add(new Part56Question
            {
                Id = $"p2m-{p.Id}",
                Kind = Part56QuestionKind.PhraseToMeaning,
                Prompt = p.En,
                Options = options,
                CorrectIndex = options.FindIndex(o => o.Equals(p.Vi, StringComparison.OrdinalIgnoreCase)),
                Explanation = $"{p.En} = {p.Vi}",
                RelatedId = p.Id
            });
        }
        return list;
    }

    private static List<Part56Question> BuildWordForm(ToeicPart56Data data, Random rng)
    {
        var list = new List<Part56Question>();
        var anyForms = data.WordGroups
            .SelectMany(g => FormsOf(g).Select(f => (g, Form: f)))
            .Where(x => !string.IsNullOrWhiteSpace(x.Form))
            .ToList();

        foreach (var g in data.WordGroups)
        {
            var forms = FormsOf(g);
            for (var ci = 0; ci < g.Collocations.Count; ci++)
            {
                var colloc = g.Collocations[ci];
                if (string.IsNullOrWhiteSpace(colloc.En)) continue;

                var matched = FindMatchedForm(colloc.En, forms);
                if (matched is null) continue;

                var regex = new Regex(@"\b" + Regex.Escape(matched) + @"\b", RegexOptions.IgnoreCase);
                var masked = regex.Replace(colloc.En, "___", 1);
                if (!masked.Contains("___")) continue;

                var options = new List<string> { matched };
                foreach (var f in forms.OrderBy(_ => rng.Next()))
                {
                    if (options.Count >= 4) break;
                    AddOption(options, f);
                }

                var primaryPos = PrimaryPos(g.Pos);
                var samePos = anyForms
                    .Where(x => x.g.Id != g.Id && string.Equals(PrimaryPos(x.g.Pos), primaryPos, StringComparison.OrdinalIgnoreCase))
                    .OrderBy(_ => rng.Next());
                foreach (var (_, form) in samePos)
                {
                    if (options.Count >= 4) break;
                    AddOption(options, form);
                }
                foreach (var (_, form) in anyForms.OrderBy(_ => rng.Next()))
                {
                    if (options.Count >= 4) break;
                    AddOption(options, form);
                }
                if (options.Count < 4) continue;
                Shuffle(options, rng);

                list.Add(new Part56Question
                {
                    Id = $"wf-{g.Id}-{ci}",
                    Kind = Part56QuestionKind.WordForm,
                    Prompt = masked,
                    Options = options,
                    CorrectIndex = options.FindIndex(o => o.Equals(matched, StringComparison.OrdinalIgnoreCase)),
                    Explanation = $"{matched}: {colloc.En} — {colloc.Vi}",
                    RelatedId = g.Id
                });
            }
        }
        return list;
    }

    private static List<string> FormsOf(ToeicPart56WordGroup g)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(g.Base)) set.Add(g.Base.Trim());
        foreach (var f in g.Family)
        {
            if (!string.IsNullOrWhiteSpace(f.Form)) set.Add(f.Form.Trim());
        }
        return set.ToList();
    }

    private static string? FindMatchedForm(string collocation, List<string> forms)
    {
        foreach (var form in forms.OrderByDescending(f => f.Length))
        {
            if (Regex.IsMatch(collocation, @"\b" + Regex.Escape(form) + @"\b", RegexOptions.IgnoreCase))
                return form;
        }
        return null;
    }

    private static string PrimaryPos(string pos)
    {
        if (string.IsNullOrWhiteSpace(pos)) return "";
        var token = pos.Split(new[] { ',', '/', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
        return token.ToLowerInvariant();
    }

    private static bool IsCloze(string? cloze, string? answer) =>
        !string.IsNullOrWhiteSpace(cloze) && cloze.Contains("___") && !string.IsNullOrWhiteSpace(answer);

    private static void AddOption(List<string> options, string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return;
        var trimmed = candidate.Trim();
        if (!options.Any(o => o.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
            options.Add(trimmed);
    }

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
