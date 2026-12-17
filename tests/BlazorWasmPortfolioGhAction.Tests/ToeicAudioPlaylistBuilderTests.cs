using System.Text.Json;
using BlazorWasmPortfolioGhAction.Pages;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicAudioPlaylistBuilderTests
{
    private static ToeicData LoadToeicData()
    {
        var path = ToeicJsonTest.FindDataPath("toeic.vi.json");
        Assert.True(File.Exists(path), $"File not found at: {path}");
        var json = File.ReadAllText(path);
        var data = JsonSerializer.Deserialize<ToeicData>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        Assert.NotNull(data);
        return data;
    }

    [Fact]
    public void GetChannels_ReturnsAllSixChannelsWithItems()
    {
        var data = LoadToeicData();
        var channels = ToeicAudioPlaylistBuilder.GetChannels(data);

        Assert.Equal(6, channels.Count);
        Assert.All(channels, c =>
        {
            Assert.False(string.IsNullOrWhiteSpace(c.Id));
            Assert.False(string.IsNullOrWhiteSpace(c.Title));
            Assert.True(c.ItemCount > 0, $"Channel {c.Id} should have items");
        });
    }

    [Theory]
    [InlineData(ToeicAudioChannelId.Immersion)]
    [InlineData(ToeicAudioChannelId.Modules)]
    [InlineData(ToeicAudioChannelId.Traps)]
    [InlineData(ToeicAudioChannelId.AdvancedVocab)]
    [InlineData(ToeicAudioChannelId.Grammar)]
    [InlineData(ToeicAudioChannelId.VocabTopics)]
    public void BuildPlaylist_AllChannelsProduceNonEmptyValidTracks(string channelId)
    {
        var data = LoadToeicData();
        var settings = new ToeicAudioSettings
        {
            ChannelId = channelId,
            LanguageMode = ToeicAudioLanguageMode.EnVi,
            VocabCategoryId = "cat-business"
        };

        var tracks = ToeicAudioPlaylistBuilder.BuildPlaylist(data, settings);

        Assert.NotEmpty(tracks);
        Assert.All(tracks, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Id));
            Assert.False(string.IsNullOrWhiteSpace(t.Title));
            Assert.NotEmpty(t.Segments);
            Assert.All(t.Segments, s =>
            {
                Assert.False(string.IsNullOrWhiteSpace(s.Text));
                Assert.True(s.Lang is "en" or "vi");
            });
        });
    }

    [Theory]
    [InlineData(ToeicAudioChannelId.Immersion)]
    [InlineData(ToeicAudioChannelId.Modules)]
    [InlineData(ToeicAudioChannelId.Traps)]
    [InlineData(ToeicAudioChannelId.AdvancedVocab)]
    [InlineData(ToeicAudioChannelId.Grammar)]
    [InlineData(ToeicAudioChannelId.VocabTopics)]
    public void BuildPlaylist_EnOnlyModeFiltersOutVietnameseSegments(string channelId)
    {
        var data = LoadToeicData();
        var settings = new ToeicAudioSettings
        {
            ChannelId = channelId,
            LanguageMode = ToeicAudioLanguageMode.EnOnly,
            VocabCategoryId = "cat-business"
        };

        var tracks = ToeicAudioPlaylistBuilder.BuildPlaylist(data, settings);

        Assert.NotEmpty(tracks);
        Assert.All(tracks, t =>
        {
            Assert.NotEmpty(t.Segments);
            Assert.All(t.Segments, s => Assert.Equal("en", s.Lang));
        });
    }

    [Fact]
    public void BuildPlaylist_ShuffleChangesOrderDeterministicallyWithSeed()
    {
        var data = LoadToeicData();
        var ordered = ToeicAudioPlaylistBuilder.BuildPlaylist(data, new ToeicAudioSettings
        {
            ChannelId = ToeicAudioChannelId.Modules,
            Shuffle = false
        });
        var shuffled = ToeicAudioPlaylistBuilder.BuildPlaylist(data, new ToeicAudioSettings
        {
            ChannelId = ToeicAudioChannelId.Modules,
            Shuffle = true
        }, new Random(42));

        Assert.Equal(ordered.Count, shuffled.Count);
        Assert.NotEqual(ordered.Select(t => t.Id), shuffled.Select(t => t.Id));
    }

    [Fact]
    public void SanitizeForSpeech_RemovesMarkdownAndArrows()
    {
        var result = ToeicAudioPlaylistBuilder.SanitizeForSpeech("**Mandatory** `compliance` → [required] + extra");
        Assert.DoesNotContain("*", result);
        Assert.DoesNotContain("`", result);
        Assert.DoesNotContain("→", result);
        Assert.DoesNotContain("[", result);
        Assert.DoesNotContain("]", result);
        Assert.Contains("plus", result);
    }
}
