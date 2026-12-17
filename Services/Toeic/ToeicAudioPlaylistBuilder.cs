using System.Text.RegularExpressions;
using BlazorWasmPortfolioGhAction.Pages;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

/// <summary>
/// Compiles structured TOEIC Hub content from <see cref="ToeicData"/> into playable audio tracks
/// across 6 radio channels without duplicating static JSON assets.
/// </summary>
public static partial class ToeicAudioPlaylistBuilder
{
    [GeneratedRegex(@"[*_`]+")]
    private static partial Regex MarkdownSymbolsRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    public static List<ToeicAudioChannelInfo> GetChannels(ToeicData data)
    {
        var immersionCount =
            data.SpeakingPrompts.Count +
            data.WritingTemplates.Count +
            data.Modules.Sum(m => m.CheatItems.Count(c => !string.IsNullOrWhiteSpace(c.FormulaOrExample))) +
            data.PhrasalVerbs.Count(p => !string.IsNullOrWhiteSpace(p.Example));

        var advVocabCount = data.ConfusingWords.Count + data.PhrasalVerbs.Count + data.Paraphrases.Sum(g => g.Pairs.Count);
        var totalWords = data.VocabCategories.Sum(c => c.Items.Count);

        return new List<ToeicAudioChannelInfo>
        {
            new()
            {
                Id = ToeicAudioChannelId.Immersion,
                Title = "English Immersion",
                Description = L(data,
                    "100% tiếng Anh: bài mẫu Speaking/Writing, câu ví dụ công sở và cụm động từ chuẩn luyện tai nghe.",
                    "100% English: Speaking/Writing sample answers, office example sentences and phrasal verbs for listening practice."),
                Icon = "bi-headphones",
                Badge = "100% EN",
                ItemCount = immersionCount
            },
            new()
            {
                Id = ToeicAudioChannelId.Modules,
                Title = L(data, "28 Chuyên Đề Podcast", "28 Topics Podcast"),
                Description = L(data,
                    "Nghe tóm tắt và thuật ngữ đắt giá của 28 chuyên đề tri thức TOEIC theo từng nhóm kỹ năng.",
                    "Listen to summaries and key terms of 28 TOEIC knowledge topics, grouped by skill."),
                Icon = "bi-collection-play-fill",
                Badge = $"{data.Modules.Count} {L(data, "Chuyên đề", "Topics")}",
                ItemCount = data.Modules.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.Traps,
                Title = L(data, "Bẫy Đề Thi & Mẹo 5s", "Traps & 5s Tips"),
                Description = L(data,
                    "Nghe phân tích cạm bẫy Part 1–7 kèm câu bẫy, đáp án đúng và mẹo phản xạ nhanh.",
                    "Listen to Part 1–7 trap analyses with trap choices, correct answers and quick reflex tips."),
                Icon = "bi-shield-exclamation",
                Badge = $"{data.Traps.Count + data.QuickTricks.Count} {L(data, "Mục", "Items")}",
                ItemCount = data.Traps.Count + data.QuickTricks.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.AdvancedVocab,
                Title = L(data, "Từ Vựng Nâng Cao", "Advanced Vocab"),
                Description = L(data,
                    "Cặp từ dễ nhầm lẫn, cụm động từ (Phrasal Verbs) và nhóm từ Paraphrase hay gặp nhất.",
                    "Most common confusable word pairs, phrasal verbs and paraphrase groups."),
                Icon = "bi-lightning-charge-fill",
                Badge = $"{advVocabCount} {L(data, "Mục", "Items")}",
                ItemCount = advVocabCount
            },
            new()
            {
                Id = ToeicAudioChannelId.Grammar,
                Title = L(data, "Ngữ Pháp 12 Trụ Cột", "12 Grammar Pillars"),
                Description = L(data,
                    "Hệ thống công thức, quy tắc nhận diện nhanh và mẫu câu ví dụ trọng tâm Part 5–6.",
                    "Formulas, quick recognition rules and core example sentences for Part 5–6."),
                Icon = "bi-diagram-3-fill",
                Badge = $"{data.GrammarTopics.Count} {L(data, "Trụ cột", "Pillars")}",
                ItemCount = data.GrammarTopics.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.VocabTopics,
                Title = L(data, "Từ Vựng 42 Chủ Đề", "42 Vocabulary Topics"),
                Description = L(data,
                    "Toàn bộ kho từ vựng theo chủ đề, hỗ trợ lọc từ cốt lõi (Must-Know) hoặc phát theo từng bộ.",
                    "Full vocabulary bank by topic, with filter for core (Must-Know) words or playback by set."),
                Icon = "bi-journal-bookmark-fill",
                Badge = $"{totalWords} {L(data, "Từ", "Words")}",
                ItemCount = totalWords
            }
        };
    }

    public static List<ToeicAudioTrack> BuildPlaylist(ToeicData data, ToeicAudioSettings settings, Random? rng = null)
    {
        var tracks = settings.ChannelId switch
        {
            ToeicAudioChannelId.Immersion => BuildImmersionTracks(data),
            ToeicAudioChannelId.Modules => BuildModuleTracks(data, settings),
            ToeicAudioChannelId.Traps => BuildTrapTracks(data, settings),
            ToeicAudioChannelId.AdvancedVocab => BuildAdvancedVocabTracks(data, settings),
            ToeicAudioChannelId.Grammar => BuildGrammarTracks(data, settings),
            ToeicAudioChannelId.VocabTopics => BuildVocabTopicTracks(data, settings),
            _ => BuildImmersionTracks(data)
        };

        if (settings.LanguageMode == ToeicAudioLanguageMode.EnOnly)
        {
            foreach (var track in tracks)
            {
                track.Segments = track.Segments
                    .Where(s => s.Lang == "en" && !string.IsNullOrWhiteSpace(s.Text))
                    .ToList();
            }
            tracks = tracks.Where(t => t.Segments.Count > 0).ToList();
        }

        if (settings.Shuffle && tracks.Count > 1)
        {
            var random = rng ?? Random.Shared;
            for (int i = tracks.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (tracks[i], tracks[j]) = (tracks[j], tracks[i]);
            }
        }

        return tracks;
    }

    public static string SanitizeForSpeech(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var cleaned = MarkdownSymbolsRegex().Replace(text, "");
        cleaned = cleaned
            .Replace("→", ", ")
            .Replace("->", ", ")
            .Replace("•", ". ")
            .Replace("|", ", ")
            .Replace("+", " plus ")
            .Replace("[", "")
            .Replace("]", "");
        cleaned = MultiSpaceRegex().Replace(cleaned, " ").Trim();
        return cleaned;
    }

    private static string L(ToeicData data, string vi, string en) => data.IsEnglish ? en : vi;

    private static string ViLang(ToeicData data) => data.IsEnglish ? "en" : "vi";

    private static void AddSegment(List<ToeicAudioSegment> segments, string lang, string? text, string phase, string? display = null)
    {
        var speech = SanitizeForSpeech(text);
        if (string.IsNullOrWhiteSpace(speech)) return;
        segments.Add(new ToeicAudioSegment
        {
            Lang = lang,
            Text = speech,
            Phase = phase,
            Display = string.IsNullOrWhiteSpace(display) ? text!.Trim() : display.Trim()
        });
    }

    private static List<ToeicAudioTrack> BuildImmersionTracks(ToeicData data)
    {
        var tracks = new List<ToeicAudioTrack>();

        foreach (var sp in data.SpeakingPrompts)
        {
            var segs = new List<ToeicAudioSegment>();
            AddSegment(segs, "en", sp.PromptText, "en", $"Prompt: {sp.PromptText}");
            AddSegment(segs, "en", sp.SampleAnswer, "example", sp.SampleAnswer);
            foreach (var phrase in sp.HighScorePhrases)
            {
                AddSegment(segs, "en", phrase, "en", $"Key phrase: {phrase}");
            }
            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"imm-sp-{sp.Id}",
                    Title = $"Speaking {sp.Part}: {sp.Title}",
                    Subtitle = "Speaking Sample & Phrases",
                    Category = "English Immersion",
                    Segments = segs
                });
            }
        }

        foreach (var wr in data.WritingTemplates)
        {
            var segs = new List<ToeicAudioSegment>();
            AddSegment(segs, "en", wr.Scenario, "en", $"Scenario: {wr.Scenario}");
            AddSegment(segs, "en", wr.SampleFullResponse, "example", wr.SampleFullResponse);
            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"imm-wr-{wr.Id}",
                    Title = $"Writing {wr.Task}: {wr.Title}",
                    Subtitle = "Writing Blueprint Response",
                    Category = "English Immersion",
                    Segments = segs
                });
            }
        }

        foreach (var mod in data.Modules)
        {
            var segs = new List<ToeicAudioSegment>();
            foreach (var cheat in mod.CheatItems)
            {
                if (!string.IsNullOrWhiteSpace(cheat.Term))
                {
                    AddSegment(segs, "en", cheat.Term, "en", cheat.Term);
                }
                if (!string.IsNullOrWhiteSpace(cheat.FormulaOrExample))
                {
                    AddSegment(segs, "en", cheat.FormulaOrExample, "example", cheat.FormulaOrExample);
                }
            }
            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"imm-mod-{mod.Id}",
                    Title = mod.Title,
                    Subtitle = $"Module {mod.Num} · {mod.Category}",
                    Category = "English Immersion",
                    Segments = segs
                });
            }
        }

        if (data.PhrasalVerbs.Count > 0)
        {
            var segs = new List<ToeicAudioSegment>();
            foreach (var pv in data.PhrasalVerbs)
            {
                AddSegment(segs, "en", pv.Verb, "en", pv.Verb);
                AddSegment(segs, "en", pv.Example, "example", pv.Example);
            }
            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = "imm-phrasal-verbs",
                    Title = "Business Phrasal Verbs in Context",
                    Subtitle = $"{data.PhrasalVerbs.Count} Phrasal Verbs",
                    Category = "English Immersion",
                    Segments = segs
                });
            }
        }

        return tracks;
    }

    private static List<ToeicAudioTrack> BuildModuleTracks(ToeicData data, ToeicAudioSettings settings)
    {
        var tracks = new List<ToeicAudioTrack>();
        var viFirst = settings.LanguageMode == ToeicAudioLanguageMode.ViEn;
        var filtered = string.Equals(settings.ModuleCategoryFilter, "All", StringComparison.OrdinalIgnoreCase)
            ? data.Modules
            : data.Modules.Where(m => string.Equals(m.Category, settings.ModuleCategoryFilter, StringComparison.OrdinalIgnoreCase));

        foreach (var mod in filtered)
        {
            var segs = new List<ToeicAudioSegment>();
            var header = L(data, $"Chuyên đề {mod.Num}: {mod.Title}", $"Topic {mod.Num}: {mod.Title}");
            AddSegment(segs, ViLang(data), header, "vi", header);
            AddSegment(segs, "en", mod.Title, "en", mod.Title);
            AddSegment(segs, ViLang(data), mod.Summary, "vi", mod.Summary);

            foreach (var cheat in mod.CheatItems)
            {
                if (viFirst)
                {
                    AddSegment(segs, ViLang(data), cheat.Meaning, "vi", cheat.Meaning);
                    AddSegment(segs, "en", cheat.Term, "en", cheat.Term);
                }
                else
                {
                    AddSegment(segs, "en", cheat.Term, "en", cheat.Term);
                    AddSegment(segs, ViLang(data), cheat.Meaning, "vi", cheat.Meaning);
                }
                AddSegment(segs, "en", cheat.FormulaOrExample, "example", cheat.FormulaOrExample);
            }

            foreach (var kp in mod.KeyPoints.Take(3))
            {
                AddSegment(segs, ViLang(data), kp, "tip", kp);
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"mod-{mod.Id}",
                    Title = $"[{mod.Num}] {mod.Title}",
                    Subtitle = mod.Skill,
                    Category = L(data, "28 Chuyên Đề", "28 Topics"),
                    Segments = segs
                });
            }
        }

        return tracks;
    }

    private static List<ToeicAudioTrack> BuildTrapTracks(ToeicData data, ToeicAudioSettings settings)
    {
        var tracks = new List<ToeicAudioTrack>();
        var viFirst = settings.LanguageMode == ToeicAudioLanguageMode.ViEn;

        foreach (var trap in data.Traps)
        {
            var segs = new List<ToeicAudioSegment>();
            if (!viFirst)
            {
                AddSegment(segs, "en", trap.TrapChoice, "en", $"Trap: {trap.TrapChoice}");
                AddSegment(segs, "en", trap.CorrectChoice, "example", $"Correct: {trap.CorrectChoice}");
            }
            AddSegment(segs, ViLang(data), $"{trap.Part}: {trap.Name}. {trap.Description}", "vi", $"{trap.Part}: {trap.Name}");
            if (viFirst)
            {
                AddSegment(segs, "en", trap.TrapChoice, "en", $"Trap: {trap.TrapChoice}");
                AddSegment(segs, "en", trap.CorrectChoice, "example", $"Correct: {trap.CorrectChoice}");
            }
            AddSegment(segs, ViLang(data), $"{L(data, "Giải thích:", "Explanation:")} {trap.Explanation}", "vi", trap.Explanation);
            if (!string.IsNullOrWhiteSpace(trap.ProTip))
            {
                AddSegment(segs, ViLang(data), $"{L(data, "Mẹo:", "Tip:")} {trap.ProTip}", "tip", $"{L(data, "Mẹo:", "Tip:")} {trap.ProTip}");
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"trap-{trap.Id}",
                    Title = $"{trap.Part} · {trap.Name}",
                    Subtitle = $"{L(data, "Mức độ:", "Level:")} {trap.DangerLevel}",
                    Category = L(data, "Bẫy Đề Thi", "Trap"),
                    Segments = segs
                });
            }
        }

        foreach (var trick in data.QuickTricks)
        {
            var segs = new List<ToeicAudioSegment>();
            AddSegment(segs, ViLang(data), $"{L(data, "Mẹo 5 giây", "5s Tip")} {trick.Part}: {trick.Title}. {trick.Rule}", "tip", $"{trick.Title}: {trick.Rule}");
            AddSegment(segs, "en", trick.Example, "example", trick.Example);

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"trick-{trick.Id}",
                    Title = $"{L(data, "Mẹo 5s", "5s Tip")} {trick.Part}: {trick.Title}",
                    Subtitle = L(data, $"Tiết kiệm ~{trick.TimeSaveSeconds}s/câu", $"Saves ~{trick.TimeSaveSeconds}s/question"),
                    Category = L(data, "Mẹo 5s", "5s Tip"),
                    Segments = segs
                });
            }
        }

        return tracks;
    }

    private static List<ToeicAudioTrack> BuildAdvancedVocabTracks(ToeicData data, ToeicAudioSettings settings)
    {
        var tracks = new List<ToeicAudioTrack>();
        var viFirst = settings.LanguageMode == ToeicAudioLanguageMode.ViEn;

        foreach (var pair in data.ConfusingWords)
        {
            var segs = new List<ToeicAudioSegment>();
            if (viFirst)
            {
                AddSegment(segs, ViLang(data), pair.Meaning1, "vi", $"{pair.Word1}: {pair.Meaning1}");
                AddSegment(segs, "en", pair.Word1, "en", pair.Word1);
                AddSegment(segs, "en", pair.Example1, "example", pair.Example1);
                AddSegment(segs, ViLang(data), pair.Meaning2, "vi", $"{pair.Word2}: {pair.Meaning2}");
                AddSegment(segs, "en", pair.Word2, "en", pair.Word2);
                AddSegment(segs, "en", pair.Example2, "example", pair.Example2);
            }
            else
            {
                AddSegment(segs, "en", pair.Word1, "en", $"{pair.Word1} ({pair.Pos1})");
                AddSegment(segs, ViLang(data), pair.Meaning1, "vi", pair.Meaning1);
                AddSegment(segs, "en", pair.Example1, "example", pair.Example1);
                AddSegment(segs, "en", pair.Word2, "en", $"{pair.Word2} ({pair.Pos2})");
                AddSegment(segs, ViLang(data), pair.Meaning2, "vi", pair.Meaning2);
                AddSegment(segs, "en", pair.Example2, "example", pair.Example2);
            }
            AddSegment(segs, ViLang(data), $"{L(data, "Phân biệt:", "Distinction:")} {pair.DistinctionTip}", "tip", pair.DistinctionTip);

            tracks.Add(new ToeicAudioTrack
            {
                Id = $"conf-{pair.Word1}-{pair.Word2}",
                Title = pair.PairTitle,
                Subtitle = L(data, "Cặp từ dễ nhầm lẫn", "Confusable Pairs"),
                Category = L(data, "Từ Vựng Nâng Cao", "Advanced Vocab"),
                Segments = segs
            });
        }

        foreach (var pv in data.PhrasalVerbs)
        {
            var segs = new List<ToeicAudioSegment>();
            if (viFirst)
            {
                AddSegment(segs, ViLang(data), pv.MeaningVi, "vi", pv.MeaningVi);
                AddSegment(segs, "en", pv.Verb, "en", pv.Verb);
            }
            else
            {
                AddSegment(segs, "en", pv.Verb, "en", pv.Verb);
                AddSegment(segs, ViLang(data), pv.MeaningVi, "vi", pv.MeaningVi);
            }
            if (!string.IsNullOrWhiteSpace(pv.Synonym))
            {
                AddSegment(segs, "en", pv.Synonym, "en", $"Synonyms: {pv.Synonym}");
            }
            AddSegment(segs, "en", pv.Example, "example", pv.Example);

            tracks.Add(new ToeicAudioTrack
            {
                Id = $"pv-{pv.Verb}",
                Title = pv.Verb,
                Subtitle = $"{L(data, "Đồng nghĩa:", "Synonyms:")} {pv.Synonym}",
                Category = "Phrasal Verbs",
                Segments = segs
            });
        }

        foreach (var group in data.Paraphrases)
        {
            foreach (var item in group.Pairs)
            {
                var segs = new List<ToeicAudioSegment>();
                var paraphraseList = string.Join(", ", item.Paraphrases);
                if (viFirst)
                {
                    AddSegment(segs, ViLang(data), item.Vi, "vi", item.Vi);
                    AddSegment(segs, "en", $"{item.Original}. {paraphraseList}", "en", $"{item.Original} → {paraphraseList}");
                }
                else
                {
                    AddSegment(segs, "en", item.Original, "en", item.Original);
                    AddSegment(segs, "en", paraphraseList, "example", $"Paraphrases: {paraphraseList}");
                    AddSegment(segs, ViLang(data), item.Vi, "vi", item.Vi);
                }

                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"para-{item.Original}",
                    Title = item.Original,
                    Subtitle = $"{group.Title} · Paraphrase",
                    Category = "Paraphrases",
                    Segments = segs
                });
            }
        }

        return tracks;
    }

    private static List<ToeicAudioTrack> BuildGrammarTracks(ToeicData data, ToeicAudioSettings settings)
    {
        var tracks = new List<ToeicAudioTrack>();

        foreach (var g in data.GrammarTopics)
        {
            var segs = new List<ToeicAudioSegment>();
            AddSegment(segs, ViLang(data), g.Title, "vi", g.Title);
            foreach (var rule in g.Rules)
            {
                AddSegment(segs, ViLang(data), rule, "vi", rule);
            }
            foreach (var row in g.CheatTable.Take(5))
            {
                AddSegment(segs, ViLang(data), row.Label, "tip", row.Label);
                AddSegment(segs, "en", row.Examples, "example", row.Examples);
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"gram-{g.Id}",
                    Title = g.Title,
                    Subtitle = g.Formula,
                    Category = L(data, "12 Trụ Cột Ngữ Pháp", "12 Grammar Pillars"),
                    Segments = segs
                });
            }
        }

        return tracks;
    }

    private static List<ToeicAudioTrack> BuildVocabTopicTracks(ToeicData data, ToeicAudioSettings settings)
    {
        var tracks = new List<ToeicAudioTrack>();
        var viFirst = settings.LanguageMode == ToeicAudioLanguageMode.ViEn;

        var cats = string.IsNullOrWhiteSpace(settings.VocabCategoryId) || settings.VocabCategoryId == "all"
            ? data.VocabCategories
            : data.VocabCategories.Where(c => string.Equals(c.Id, settings.VocabCategoryId, StringComparison.OrdinalIgnoreCase));

        foreach (var cat in cats)
        {
            var words = settings.MustKnowOnly
                ? cat.Items.Where(w => w.IsMustKnow)
                : cat.Items;

            foreach (var w in words)
            {
                var segs = new List<ToeicAudioSegment>();
                if (viFirst)
                {
                    AddSegment(segs, ViLang(data), w.Vi, "vi", w.Vi);
                    AddSegment(segs, "en", w.En, "en", $"{w.En} {w.Ipa} ({w.Pos})");
                }
                else
                {
                    AddSegment(segs, "en", w.En, "en", $"{w.En} {w.Ipa} ({w.Pos})");
                    AddSegment(segs, ViLang(data), w.Vi, "vi", w.Vi);
                }

                if (!string.IsNullOrWhiteSpace(w.Collocation))
                {
                    AddSegment(segs, "en", w.Collocation, "en", $"Collocation: {w.Collocation}");
                }
                AddSegment(segs, "en", w.Example, "example", w.Example);

                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"voc-{cat.Id}-{w.En}",
                    Title = $"{w.En} ({w.Pos})",
                    Subtitle = cat.Name,
                    Category = cat.Name,
                    Segments = segs
                });
            }
        }

        return tracks;
    }
}
