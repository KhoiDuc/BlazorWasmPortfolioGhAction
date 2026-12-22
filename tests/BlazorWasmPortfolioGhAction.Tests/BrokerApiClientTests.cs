using System.Net;
using BlazorWasmPortfolioGhAction.Models.Trading.Broker;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BlazorWasmPortfolioGhAction.Tests;

public class BrokerApiClientTests
{
    private const string PortfolioJson = "{\"updatedAt\":\"2026-01-01T00:00:00\",\"positions\":[],\"closedPositions\":[]}";
    private const string Precondition = "Portfolio đã thay đổi trên server. Hãy tải lại portfolio rồi thử lại.";

    private static (BrokerApiClient Client, StubHandler Handler, FakeBrokerAuth Auth, FakeNavigation Nav) Create(
        Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var auth = new FakeBrokerAuth();
        var nav = new FakeNavigation();
        var client = new BrokerApiClient(
            new HttpClient(handler),
            TestConfig.WithBaseUrl("https://api.test"),
            new KeyLocalizer(),
            auth,
            nav,
            new FakeCulture(),
            NullLogger<BrokerApiClient>.Instance);
        return (client, handler, auth, nav);
    }

    private static HttpResponseMessage Get(string etag = "\"v1\"") =>
        StubResponse.Json(PortfolioJson, etag: etag);

    [Fact]
    public async Task Get_stores_etag_and_next_put_sends_if_match()
    {
        var (client, handler, _, _) = Create(req =>
            req.Method == HttpMethod.Get ? Get() : StubResponse.Json("", etag: "\"v2\""));

        await client.GetPortfolioAsync();
        var result = await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.True(result.Ok);
        Assert.Equal("\"v1\"", handler.Requests[^1].Headers.IfMatch.Single().Tag);
    }

    [Fact]
    public async Task Put_without_prior_get_sends_no_if_match()
    {
        var (client, handler, _, _) = Create(_ => StubResponse.Json("", etag: "\"v1\""));

        var result = await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.True(result.Ok);
        Assert.Empty(handler.Requests[^1].Headers.IfMatch);
    }

    [Fact]
    public async Task Put_412_returns_reload_message_without_throwing()
    {
        var (client, _, _, _) = Create(req =>
            req.Method == HttpMethod.Get ? Get() : StubResponse.Json("{}", (HttpStatusCode)412));

        await client.GetPortfolioAsync();
        var result = await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.False(result.Ok);
        Assert.Equal(Precondition, result.Error);
    }

    [Fact]
    public async Task Put_200_replaces_etag_for_following_put()
    {
        var (client, handler, _, _) = Create(req =>
            req.Method == HttpMethod.Get ? Get() : StubResponse.Json("", etag: "\"v2\""));

        await client.GetPortfolioAsync();
        await client.SavePortfolioAsync(new BrokerPortfolio());
        await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.Equal("\"v1\"", handler.Requests[1].Headers.IfMatch.Single().Tag);
        Assert.Equal("\"v2\"", handler.Requests[2].Headers.IfMatch.Single().Tag);
    }

    [Fact]
    public async Task Put_401_logs_out_and_navigates_to_login()
    {
        var (client, _, auth, nav) = Create(_ => StubResponse.Json("", HttpStatusCode.Unauthorized));

        var result = await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.False(result.Ok);
        Assert.Equal("Trading_BrokerApi_Unauthorized", result.Error);
        Assert.True(auth.LoggedOut);
        Assert.Contains("trading/login", nav.LastNavigation ?? "");
    }

    [Fact]
    public async Task Put_timeout_returns_timeout_message_without_throwing()
    {
        var (client, _, _, _) = Create(_ => throw new TaskCanceledException("timeout"));

        var result = await client.SavePortfolioAsync(new BrokerPortfolio());

        Assert.False(result.Ok);
        Assert.Equal("Trading_BrokerApi_Timeout", result.Error);
    }
}
