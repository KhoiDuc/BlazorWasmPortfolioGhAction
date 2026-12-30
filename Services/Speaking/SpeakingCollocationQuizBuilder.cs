using System;
using System.Collections.Generic;
using System.Linq;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Speaking;

public enum CollocationQuestionKind
{
    CollocationToMeaning,
    MeaningToCollocation,
    MissingWord
}

public sealed class CollocationQuestion
{
    public string Id { get; set; } = "";
    public CollocationQuestionKind Kind { get; set; }
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string Explanation { get; set; } = "";
    public string RelatedId { get; set; } = "";
    public string Topic { get; set; } = "";
    public string Level { get; set; } = "";
}

/// <summary>
/// Deterministic IELTS Writing collocations quiz generator. All randomness comes from the injected
/// <see cref="Random"/> so tests can seed it.
/// </summary>
public static class SpeakingCollocationQuizBuilder
{
    public const int DefaultSessionSize = 10;
    public const string Blank = "_____";
    private const int OptionCount = 4;

    public static List<CollocationQuestion> BuildSession(SpeakingCollocationData data, int count, Random rng)
    {
        var items = ValidItems(data);
        if (items.Count < OptionCount || count <= 0) return new List<CollocationQuestion>();

        var pools = new[]
        {
            BuildCollocationToMeaning(items, rng),
            BuildMeaningToCollocation(items, rng),
            BuildMissingWord(items, rng)
        };
        foreach (var pool in pools) Shuffle(pool, rng);

        var result = new List<CollocationQuestion>();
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

    private static List<CollocationQuestion> BuildCollocationToMeaning(List<SpeakingCollocationItem> items, Random rng)
    {
        var pool = items.Select(x => x.Meaning).ToList();
        var list = new List<CollocationQuestion>();
        foreach (var item in items)
        {
            var q = Build(
                $"c2m-{item.Id}",
                CollocationQuestionKind.CollocationToMeaning,
                item.Collocation,
                item.Meaning,
                item,
                pool,
                rng);
            if (q != null) list.Add(q);
        }
        return list;
    }

    private static List<CollocationQuestion> BuildMeaningToCollocation(List<SpeakingCollocationItem> items, Random rng)
    {
        var pool = items.Select(x => x.Collocation).ToList();
        var list = new List<CollocationQuestion>();
        foreach (var item in items)
        {
            var q = Build(
                $"m2c-{item.Id}",
                CollocationQuestionKind.MeaningToCollocation,
                item.Meaning,
                item.Collocation,
                item,
                pool,
                rng);
            if (q != null) list.Add(q);
        }
        return list;
    }

    private static List<CollocationQuestion> BuildMissingWord(List<SpeakingCollocationItem> items, Random rng)
    {
        var targets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var word = PickTargetWord(item.Collocation);
            if (word.Length > 0) targets[item.Id] = word;
        }
        var wordPool = targets.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var list = new List<CollocationQuestion>();
        foreach (var item in items)
        {
            if (!targets.TryGetValue(item.Id, out var word)) continue;
            var blanked = BlankWord(item.Collocation, word);
            if (blanked.Length == 0) continue;

            var q = Build(
                $"mw-{item.Id}",
                CollocationQuestionKind.MissingWord,
                blanked,
                word,
                item,
                wordPool,
                rng,
                wordMode: true);
            if (q != null) list.Add(q);
        }
        return list;
    }

    private static CollocationQuestion? Build(
        string id,
        CollocationQuestionKind kind,
        string prompt,
        string answer,
        SpeakingCollocationItem item,
        List<string> candidatePool,
        Random rng,
        bool wordMode = false)
    {
        if (string.IsNullOrWhiteSpace(prompt) || string.IsNullOrWhiteSpace(answer)) return null;

        var normalizedAnswer = answer.Trim();
        var options = new List<string> { normalizedAnswer };
        var candidates = new List<string>(candidatePool);
        Shuffle(candidates, rng);
        foreach (var candidate in candidates)
        {
            if (options.Count >= OptionCount) break;
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var trimmed = candidate.Trim();
            if (wordMode && trimmed.Contains(' ')) continue;
            if (!options.Any(o => o.Equals(trimmed, StringComparison.OrdinalIgnoreCase)))
                options.Add(trimmed);
        }
        if (options.Count < OptionCount) return null;

        Shuffle(options, rng);
        var correct = options.FindIndex(o => o.Equals(normalizedAnswer, StringComparison.OrdinalIgnoreCase));
        if (correct < 0) return null;

        return new CollocationQuestion
        {
            Id = id,
            Kind = kind,
            Prompt = prompt.Trim(),
            Options = options,
            CorrectIndex = correct,
            Explanation = $"{item.Collocation} = {item.Meaning}",
            RelatedId = item.Id,
            Topic = item.Topic,
            Level = item.Level
        };
    }

    /// <summary>Chooses the longest meaningful word (4+ letters) in the collocation, else the last token.</summary>
    public static string PickTargetWord(string? collocation)
    {
        if (string.IsNullOrWhiteSpace(collocation)) return "";
        var tokens = collocation.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim('(', ')', ',', '.', ';', ':'))
            .Where(t => t.Length > 0 && t != "/")
            .ToList();
        if (tokens.Count < 2) return "";
        var candidates = tokens.Where(t => t.Length >= 4).ToList();
        if (candidates.Count == 0) return tokens[^1];
        return candidates.OrderByDescending(t => t.Length).First();
    }

    /// <summary>Replaces the chosen target word in the collocation with a blank.</summary>
    public static string BlankWord(string? collocation, string? target)
    {
        if (string.IsNullOrWhiteSpace(collocation) || string.IsNullOrWhiteSpace(target)) return "";
        var text = collocation;
        var tokens = text.Split(' ');
        for (var i = 0; i < tokens.Length; i++)
        {
            var clean = tokens[i].Trim('(', ')', ',', '.', ';', ':');
            if (clean.Equals(target.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                tokens[i] = tokens[i].Replace(clean, Blank, StringComparison.OrdinalIgnoreCase);
                return string.Join(' ', tokens);
            }
        }
        return "";
    }

    private static List<SpeakingCollocationItem> ValidItems(SpeakingCollocationData data) =>
        data.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.Collocation) && !string.IsNullOrWhiteSpace(i.Meaning))
            .ToList();

    private static void Shuffle<T>(IList<T> list, Random rng)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}
