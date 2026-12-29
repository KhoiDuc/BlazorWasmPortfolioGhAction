using System;
using System.Collections.Generic;
using System.Linq;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

public enum Part34QuestionKind
{
    OriginalToParaphrase,
    ParaphraseToOriginal,
    MeaningToParaphrase,
    MeaningToOriginal
}

public sealed class Part34Question
{
    public string Id { get; set; } = "";
    public Part34QuestionKind Kind { get; set; }
    public string Prompt { get; set; } = "";
    public List<string> Options { get; set; } = new();
    public int CorrectIndex { get; set; }
    public string Explanation { get; set; } = "";
    public string RelatedId { get; set; } = "";
}

/// <summary>
/// Deterministic Part 3–4 paraphrasing quiz generator. All randomness comes from the injected
/// <see cref="Random"/> so tests can seed it.
/// </summary>
public static class ToeicPart34QuizBuilder
{
    public const int DefaultSessionSize = 10;

    public static List<Part34Question> BuildSession(ToeicPart34Data data, int count, Random rng)
    {
        var pools = new[]
        {
            BuildOriginalToParaphrase(data, rng),
            BuildParaphraseToOriginal(data, rng),
            BuildMeaningToParaphrase(data, rng),
            BuildMeaningToOriginal(data, rng)
        };
        foreach (var pool in pools) Shuffle(pool, rng);

        var result = new List<Part34Question>();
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

    private static List<Part34Question> BuildOriginalToParaphrase(ToeicPart34Data data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"o2p-{item.Id}",
            Part34QuestionKind.OriginalToParaphrase,
            item.Original,
            item.Paraphrase,
            item,
            items.Select(x => x.Paraphrase).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static List<Part34Question> BuildParaphraseToOriginal(ToeicPart34Data data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"p2o-{item.Id}",
            Part34QuestionKind.ParaphraseToOriginal,
            item.Paraphrase,
            item.Original,
            item,
            items.Select(x => x.Original).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static List<Part34Question> BuildMeaningToParaphrase(ToeicPart34Data data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"m2p-{item.Id}",
            Part34QuestionKind.MeaningToParaphrase,
            item.Vi,
            item.Paraphrase,
            item,
            items.Select(x => x.Paraphrase).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static List<Part34Question> BuildMeaningToOriginal(ToeicPart34Data data, Random rng)
    {
        var items = ValidItems(data);
        return items.Select(item => Build(
            $"m2o-{item.Id}",
            Part34QuestionKind.MeaningToOriginal,
            item.Vi,
            item.Original,
            item,
            items.Select(x => x.Original).ToList(),
            rng)).Where(q => q != null).Select(q => q!).ToList();
    }

    private static Part34Question? Build(
        string id,
        Part34QuestionKind kind,
        string prompt,
        string answer,
        ToeicPart34Item item,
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

        var pair = $"{item.Original} = {item.Paraphrase}";
        var explanation = string.IsNullOrWhiteSpace(item.Vi) ? pair : $"{pair} — {item.Vi}";

        return new Part34Question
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

    private static List<ToeicPart34Item> ValidItems(ToeicPart34Data data) =>
        data.Items
            .Where(i => !string.IsNullOrWhiteSpace(i.Original) && !string.IsNullOrWhiteSpace(i.Paraphrase))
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
