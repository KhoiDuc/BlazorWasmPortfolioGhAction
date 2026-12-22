using System.Globalization;
using System.Net;
using BlazorWasmPortfolioGhAction.Resources;
using BlazorWasmPortfolioGhAction.Services.Localization;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Localization;

namespace BlazorWasmPortfolioGhAction.Tests;

internal sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<HttpRequestMessage> Requests { get; } = new();
    public List<string?> Bodies { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(request);
        Bodies.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(ct));
        return respond(request);
    }
}

internal static class StubResponse
{
    public static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK, string? etag = null)
    {
        var response = new HttpResponseMessage(code) { Content = new StringContent(body) };
        if (etag is not null)
            response.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue(etag);
        return response;
    }
}

internal sealed class FakeBrokerAuth : IBrokerAuthService
{
    public string? Token { get; set; } = "tok";
    public bool LoggedOut { get; private set; }

    public Task<(bool Ok, string? Error)> LoginAsync(string username, string password, CancellationToken ct = default) =>
        Task.FromResult<(bool Ok, string? Error)>((false, "not used"));

    public Task LogoutAsync()
    {
        LoggedOut = true;
        return Task.CompletedTask;
    }

    public Task<string?> GetTokenAsync() => Task.FromResult(Token);
    public Task<string?> GetUsernameAsync() => Task.FromResult<string?>("alice");
}

internal sealed class FakeNavigation : NavigationManager
{
    public FakeNavigation() => Initialize("http://localhost/", "http://localhost/trading");

    public string? LastNavigation { get; private set; }

    protected override void NavigateToCore(string uri, NavigationOptions options) => LastNavigation = uri;
}

internal sealed class FakeCulture : ICultureService
{
    public CultureInfo Current => CultureInfo.InvariantCulture;
    public string UrlLang => "en";
    public bool IsEnglish => true;
    public event Action? CultureChanged { add { } remove { } }
    public Task InitializeAsync() => Task.CompletedTask;
    public Task SetCultureAsync(string cultureOrUrlLang) => Task.CompletedTask;
    public Task ToggleAsync() => Task.CompletedTask;
}

// Trả về khóa resource làm nội dung, để assert không phụ thuộc file .resx.
internal sealed class KeyLocalizer : IStringLocalizer<SharedResources>
{
    public LocalizedString this[string name] => new(name, name);
    public LocalizedString this[string name, params object[] arguments] => new(name, name);
    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => [];
}

internal static class TestConfig
{
    public static IConfiguration WithBaseUrl(string? url) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["BrokerApi:BaseUrl"] = url })
            .Build();
}
