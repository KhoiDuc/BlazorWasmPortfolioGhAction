using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

/// <summary>
/// Generates Part-5 style "word form" cloze questions from the vocab dataset:
/// blanks the headword (or its inflected form) inside the item's own example sentence.
/// ponytail: only regular inflections (s/es/ed/d/ing/ly). Irregular verbs (ratified -> ratified needs "ified") stay unused (~5%).
/// </summary>
public static class ToeicQuizBuilder
{
    public sealed record Question(ToeicWordItem Word, string Answer, string MaskedExample);

    private static readonly string[] Endings = { "", "s", "es", "ed", "d", "ing", "ly" };

    public static Question? Build(List<ToeicWordItem> pool, Random rng)
    {
        var cands = new List<(ToeicWordItem Word, string Form)>();
        foreach (var w in pool)
        {
            if (string.IsNullOrEmpty(w.Example)) continue;
            foreach (var e in Endings)
            {
                if (Regex.IsMatch(w.Example, @"\b" + Regex.Escape(w.En) + e + @"\b", RegexOptions.IgnoreCase))
                {
                    cands.Add((w, w.En + e));
                    break;
                }
            }
        }
        if (cands.Count == 0) return null;
        var pick = cands[rng.Next(cands.Count)];
        var masked = new Regex(@"\b" + Regex.Escape(pick.Form) + @"\b", RegexOptions.IgnoreCase).Replace(pick.Word.Example, "____", 1);
        return new Question(pick.Word, pick.Form, masked);
    }

    public static List<string> Options(Question q, List<ToeicWordItem> pool, Random rng)
    {
        var opts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { q.Answer };
        var decoys = new List<string> { q.Word.En };
        decoys.AddRange(FamilyForms(q.Word));
        decoys.AddRange(pool.Where(i => i.Pos == q.Word.Pos && i.En != q.Word.En).Select(i => i.En));
        foreach (var d in decoys.OrderBy(_ => rng.Next()))
        {
            if (opts.Count >= 4) break;
            opts.Add(d);
        }
        // Pool nhỏ: lấy bất kỳ từ khác trong pool
        foreach (var d in pool.Select(i => i.En).OrderBy(_ => rng.Next()))
        {
            if (opts.Count >= 4) break;
            opts.Add(d);
        }
        return opts.OrderBy(_ => rng.Next()).ToList();
    }

    public static List<string> FamilyForms(ToeicWordItem w)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (w.WordFamily == null) return set.ToList();
        foreach (var raw in new[] { w.WordFamily.V, w.WordFamily.N, w.WordFamily.Adj, w.WordFamily.Adv })
        {
            if (string.IsNullOrEmpty(raw)) continue;
            foreach (var f in raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)) set.Add(f);
        }
        return set.ToList();
    }
}
