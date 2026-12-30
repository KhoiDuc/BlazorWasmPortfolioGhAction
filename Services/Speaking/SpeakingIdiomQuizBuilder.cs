using System;
using System.Collections.Generic;
using System.Linq;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Speaking;

public enum IdiomQuestionKind
{
    IdiomToMeaning,
    MeaningToIdiom,
    ClozeToIdiom
}

public sealed class IdiomQuestion
{
    public string Id { get; set; } = "";
    public IdiomQuestionKind Kind { get; set; }
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string Explanation { get; set; } = "";
    public string RelatedId { get; set; } = "";
}

/// <summary>
/// Deterministic IELTS Speaking idioms quiz generator. All randomness comes from the injected
/// <see cref="Random"/> so tests can seed it.
/// </summary>
public static class SpeakingIdiomQuizBuilder
{
    public const int DefaultSessionSize = 10;
    public const string Blank = "_____";

    public static List<IdiomQuestion> BuildSession(SpeakingIdiomData data, int count, Random rng)
    {
        var pools = new[]
        {
            BuildIdiomToMeaning(data, rng),
            BuildMeaningToIdiom(data, rng),
            BuildClozeToIdiom(data, rng)
        };
        foreach (var pool in pools) Shuffle(pool, rng);

        var result = new List<IdiomQuestion>();
        var seenPrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenItems = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
                    if (seenPrompts.Add(q.Prompt) && seenItems.Add(q.RelatedId))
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

    private static List<IdiomQuestion> BuildIdiomToMeaning(SpeakingIdiomData data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"i2m-{item.Id}",
            IdiomQuestionKind.IdiomToMeaning,
            item.Idiom,
            item.Meaning,
            item,
            items.Select(x => x.Meaning).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static List<IdiomQuestion> BuildMeaningToIdiom(SpeakingIdiomData data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"m2i-{item.Id}",
            IdiomQuestionKind.MeaningToIdiom,
            item.Meaning,
            item.Idiom,
            item,
            items.Select(x => x.Idiom).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static List<IdiomQuestion> BuildClozeToIdiom(SpeakingIdiomData data, Random rng)
    {
        var items = ValidItems(data);
        var list = new List<IdiomQuestion>();
        foreach (var item in items)
        {
            var cloze = BuildCloze(item.Example, item.Highlight, item.Idiom);
            if (cloze.Length == 0) continue;
            var q = Build(
                $"c2i-{item.Id}",
                IdiomQuestionKind.ClozeToIdiom,
                cloze,
                item.Idiom,
                item,
                items.Select(x => x.Idiom).ToList(),
                rng);
            if (q != null) list.Add(q);
        }
        return list;
    }

    private static IdiomQuestion? Build(
        string id,
        IdiomQuestionKind kind,
        string prompt,
        string answer,
        SpeakingIdiomItem item,
        List<string> candidatePool,
        Random rng)
    {
        if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(answer)) return null;

        var options = new List<string> { answer.Trim() };
        foreach (var candidate in candidatePool.OrderBy(_ => rng.Next()))
        {
            if (options.Count >= 4) break;
            AddOption(options, candidate);
        }
        if (options.Count < 4) return null;

        Shuffle(options, rng);
        var correct = options.FindIndex(o => o.Equals(answer.Trim(), StringComparison.OrdinalIgnoreCase));
        if (correct < 0) return null;

        var explanation = $"{item.Idiom} = {item.Meaning}. {item.Example}";
        return new IdiomQuestion
        {
            Id = id,
            Kind = kind,
            Prompt = prompt.Trim(),
            Options = options,
            CorrectIndex = correct,
            Explanation = explanation,
            RelatedId = item.Id
        };
    }

    public static string BuildCloze(string? example, string? highlight, string? idiom)
    {
        if (string.IsNullOrWhiteSpace(example)) return "";
        var target = !string.IsNullOrWhiteSpace(highlight) ? highlight.Trim() : (idiom ?? "").Trim();
        if (target.Length == 0) return "";

        var idx = example.IndexOf(target, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return "";

        return (example[..idx] + Blank + example[(idx + target.Length)..]).Trim();
    }

    private static List<SpeakingIdiomItem> ValidItems(SpeakingIdiomData data) =>
        data.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.Idiom) && !string.IsNullOrWhiteSpace(i.Meaning))
            .ToList();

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
