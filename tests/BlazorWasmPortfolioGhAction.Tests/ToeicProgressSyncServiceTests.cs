using System.Net;
using System.Text.Json;
using BlazorWasmPortfolioGhAction.Services.Toeic;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class ToeicProgressSyncServiceTests
{
    // Phải khớp toeicProgressSchema phía backend (D:\broker-api\src\lib\schemas.ts).
    private static readonly string[] ExpectedKeys =
        ["learnedWords", "srs", "grammarAnswers", "mockHistory", "activityDays", "syncedAt"];

    private static ToeicProgressSnapshot Snapshot() => new()
    {
        LearnedWords = ["apple"],
        MockHistory = JsonDocument.Parse("[]").RootElement,
        ActivityDays = ["2026-01-05"],
    };

    private static (ToeicProgressSyncService Service, StubHandler Handler) Create(
        string? baseUrl, FakeBrokerAuth auth, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var service = new ToeicProgressSyncService(
            new HttpClient(handler),
            TestConfig.WithBaseUrl(baseUrl),
            auth,
            NullLogger<ToeicProgressSyncService>.Instance);
        return (service, handler);
    }

    [Fact]
    public async Task Missing_base_url_fails_without_request()
    {
        var (service, handler) = Create(null, new FakeBrokerAuth(), _ => StubResponse.Json("{}"));

        var result = await service.PushAsync(Snapshot());

        Assert.False(result.Ok);
        Assert.Contains("BrokerApi:BaseUrl", result.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Missing_token_fails_without_request()
    {
        var (service, handler) = Create("https://api.test", new FakeBrokerAuth { Token = null }, _ => StubResponse.Json("{}"));

        var result = await service.PushAsync(Snapshot());

        Assert.False(result.Ok);
        Assert.Contains("đăng nhập", result.Message);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Http_404_reports_server_not_supported()
    {
        var (service, _) = Create("https://api.test", new FakeBrokerAuth(), _ => StubResponse.Json("not found", HttpStatusCode.NotFound));

        var result = await service.PushAsync(Snapshot());

        Assert.False(result.Ok);
        Assert.Contains("Server chưa hỗ trợ đồng bộ tiến độ (HTTP 404)", result.Message);
    }

    [Fact]
    public async Task Http_200_posts_bearer_and_the_six_contract_keys()
    {
        var (service, handler) = Create("https://api.test", new FakeBrokerAuth(), _ => StubResponse.Json("{\"ok\":true}"));

        var result = await service.PushAsync(Snapshot());

        Assert.True(result.Ok);
        var request = handler.Requests[0];
        Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
        Assert.Equal("https://api.test/api/toeic/progress", request.RequestUri?.ToString());

        using var body = JsonDocument.Parse(handler.Bodies[0]!);
        var keys = body.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(k => k).ToArray();
        Assert.Equal(ExpectedKeys.OrderBy(k => k).ToArray(), keys);
    }
}
