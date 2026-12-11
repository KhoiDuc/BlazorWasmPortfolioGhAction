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
                Description = "100% tiếng Anh: bài mẫu Speaking/Writing, câu ví dụ công sở và cụm động từ chuẩn luyện tai nghe.",
                Icon = "bi-headphones",
                Badge = "100% EN",
                ItemCount = immersionCount
            },
            new()
            {
                Id = ToeicAudioChannelId.Modules,
                Title = "28 Chuyên Đề Podcast",
                Description = "Nghe tóm tắt và thuật ngữ đắt giá của 28 chuyên đề tri thức TOEIC theo từng nhóm kỹ năng.",
                Icon = "bi-collection-play-fill",
                Badge = $"{data.Modules.Count} Chuyên đề",
                ItemCount = data.Modules.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.Traps,
                Title = "Bẫy Đề Thi & Mẹo 5s",
                Description = "Nghe phân tích cạm bẫy Part 1–7 kèm câu bẫy, đáp án đúng và mẹo phản xạ nhanh.",
                Icon = "bi-shield-exclamation",
                Badge = $"{data.Traps.Count + data.QuickTricks.Count} Mục",
                ItemCount = data.Traps.Count + data.QuickTricks.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.AdvancedVocab,
                Title = "Từ Vựng Nâng Cao",
                Description = "Cặp từ dễ nhầm lẫn, cụm động từ (Phrasal Verbs) và nhóm từ Paraphrase hay gặp nhất.",
                Icon = "bi-lightning-charge-fill",
                Badge = $"{advVocabCount} Mục",
                ItemCount = advVocabCount
            },
            new()
            {
                Id = ToeicAudioChannelId.Grammar,
                Title = "Ngữ Pháp 12 Trụ Cột",
                Description = "Hệ thống công thức, quy tắc nhận diện nhanh và mẫu câu ví dụ trọng tâm Part 5–6.",
                Icon = "bi-diagram-3-fill",
                Badge = $"{data.GrammarTopics.Count} Trụ cột",
                ItemCount = data.GrammarTopics.Count
            },
            new()
            {
                Id = ToeicAudioChannelId.VocabTopics,
                Title = "Từ Vựng 42 Chủ Đề",
                Description = "Toàn bộ kho từ vựng theo chủ đề, hỗ trợ lọc từ cốt lõi (Must-Know) hoặc phát theo từng bộ.",
                Icon = "bi-journal-bookmark-fill",
                Badge = $"{totalWords} Từ",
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
            AddSegment(segs, "vi", $"Chuyên đề {mod.Num}: {mod.TitleVi}", "vi", $"Chuyên đề {mod.Num}: {mod.TitleVi}");
            AddSegment(segs, "en", mod.Title, "en", mod.Title);
            AddSegment(segs, "vi", mod.Summary, "vi", mod.Summary);

            foreach (var cheat in mod.CheatItems)
            {
                if (viFirst)
                {
                    AddSegment(segs, "vi", cheat.Meaning, "vi", cheat.Meaning);
                    AddSegment(segs, "en", cheat.Term, "en", cheat.Term);
                }
                else
                {
                    AddSegment(segs, "en", cheat.Term, "en", cheat.Term);
                    AddSegment(segs, "vi", cheat.Meaning, "vi", cheat.Meaning);
                }
                AddSegment(segs, "en", cheat.FormulaOrExample, "example", cheat.FormulaOrExample);
            }

            foreach (var kp in mod.KeyPoints.Take(3))
            {
                AddSegment(segs, "vi", kp, "tip", kp);
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"mod-{mod.Id}",
                    Title = $"[{mod.Num}] {mod.TitleVi}",
                    Subtitle = $"{mod.Title} · {mod.Skill}",
                    Category = "28 Chuyên Đề",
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
            AddSegment(segs, "vi", $"{trap.Part}: {trap.Name}. {trap.Description}", "vi", $"{trap.Part}: {trap.Name}");
            if (viFirst)
            {
                AddSegment(segs, "en", trap.TrapChoice, "en", $"Trap: {trap.TrapChoice}");
                AddSegment(segs, "en", trap.CorrectChoice, "example", $"Correct: {trap.CorrectChoice}");
            }
            AddSegment(segs, "vi", $"Giải thích: {trap.Explanation}", "vi", trap.Explanation);
            if (!string.IsNullOrWhiteSpace(trap.ProTip))
            {
                AddSegment(segs, "vi", $"Mẹo: {trap.ProTip}", "tip", $"Mẹo: {trap.ProTip}");
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"trap-{trap.Id}",
                    Title = $"{trap.Part} · {trap.Name}",
                    Subtitle = $"Mức độ: {trap.DangerLevel}",
                    Category = "Bẫy Đề Thi",
                    Segments = segs
                });
            }
        }

        foreach (var trick in data.QuickTricks)
        {
            var segs = new List<ToeicAudioSegment>();
            AddSegment(segs, "vi", $"Mẹo 5 giây {trick.Part}: {trick.Title}. {trick.Rule}", "tip", $"{trick.Title}: {trick.Rule}");
            AddSegment(segs, "en", trick.Example, "example", trick.Example);

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"trick-{trick.Id}",
                    Title = $"Mẹo 5s {trick.Part}: {trick.Title}",
                    Subtitle = $"Tiết kiệm ~{trick.TimeSaveSeconds}s/câu",
                    Category = "Mẹo 5s",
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
                AddSegment(segs, "vi", pair.Meaning1, "vi", $"{pair.Word1}: {pair.Meaning1}");
                AddSegment(segs, "en", pair.Word1, "en", pair.Word1);
                AddSegment(segs, "en", pair.Example1, "example", pair.Example1);
                AddSegment(segs, "vi", pair.Meaning2, "vi", $"{pair.Word2}: {pair.Meaning2}");
                AddSegment(segs, "en", pair.Word2, "en", pair.Word2);
                AddSegment(segs, "en", pair.Example2, "example", pair.Example2);
            }
            else
            {
                AddSegment(segs, "en", pair.Word1, "en", $"{pair.Word1} ({pair.Pos1})");
                AddSegment(segs, "vi", pair.Meaning1, "vi", pair.Meaning1);
                AddSegment(segs, "en", pair.Example1, "example", pair.Example1);
                AddSegment(segs, "en", pair.Word2, "en", $"{pair.Word2} ({pair.Pos2})");
                AddSegment(segs, "vi", pair.Meaning2, "vi", pair.Meaning2);
                AddSegment(segs, "en", pair.Example2, "example", pair.Example2);
            }
            AddSegment(segs, "vi", $"Phân biệt: {pair.DistinctionTip}", "tip", pair.DistinctionTip);

            tracks.Add(new ToeicAudioTrack
            {
                Id = $"conf-{pair.Word1}-{pair.Word2}",
                Title = pair.PairTitle,
                Subtitle = "Cặp từ dễ nhầm lẫn",
                Category = "Từ Vựng Nâng Cao",
                Segments = segs
            });
        }

        foreach (var pv in data.PhrasalVerbs)
        {
            var segs = new List<ToeicAudioSegment>();
            if (viFirst)
            {
                AddSegment(segs, "vi", pv.MeaningVi, "vi", pv.MeaningVi);
                AddSegment(segs, "en", pv.Verb, "en", pv.Verb);
            }
            else
            {
                AddSegment(segs, "en", pv.Verb, "en", pv.Verb);
                AddSegment(segs, "vi", pv.MeaningVi, "vi", pv.MeaningVi);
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
                Subtitle = $"Đồng nghĩa: {pv.Synonym}",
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
                    AddSegment(segs, "vi", item.Vi, "vi", item.Vi);
                    AddSegment(segs, "en", $"{item.Original}. {paraphraseList}", "en", $"{item.Original} → {paraphraseList}");
                }
                else
                {
                    AddSegment(segs, "en", item.Original, "en", item.Original);
                    AddSegment(segs, "en", paraphraseList, "example", $"Paraphrases: {paraphraseList}");
                    AddSegment(segs, "vi", item.Vi, "vi", item.Vi);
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
            AddSegment(segs, "vi", g.Title, "vi", g.Title);
            foreach (var rule in g.Rules)
            {
                AddSegment(segs, "vi", rule, "vi", rule);
            }
            foreach (var row in g.CheatTable.Take(5))
            {
                AddSegment(segs, "vi", row.Label, "tip", row.Label);
                AddSegment(segs, "en", row.Examples, "example", row.Examples);
            }

            if (segs.Count > 0)
            {
                tracks.Add(new ToeicAudioTrack
                {
                    Id = $"gram-{g.Id}",
                    Title = g.Title,
                    Subtitle = g.Formula,
                    Category = "12 Trụ Cột Ngữ Pháp",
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
                    AddSegment(segs, "vi", w.Vi, "vi", w.Vi);
                    AddSegment(segs, "en", w.En, "en", $"{w.En} {w.Ipa} ({w.Pos})");
                }
                else
                {
                    AddSegment(segs, "en", w.En, "en", $"{w.En} {w.Ipa} ({w.Pos})");
                    AddSegment(segs, "vi", w.Vi, "vi", w.Vi);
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
                    Subtitle = $"{cat.NameVi} · {w.Vi}",
                    Category = cat.Name,
                    Segments = segs
                });
            }
        }

        return tracks;
    }
}
