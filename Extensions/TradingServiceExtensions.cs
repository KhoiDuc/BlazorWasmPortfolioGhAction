using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace BlazorWasmPortfolioGhAction.Extensions;

public static class TradingServiceExtensions
{
    public const string TradingApiSection = "TradingApi";
    public const string TradingApiClientName = "TradingApi";
    public const string VnMarketClientName = "VnMarket";
    public const string VnCafeFClientName = "VnCafeF";

    public static IServiceCollection AddTradingServices(this IServiceCollection services, IConfiguration configuration)
    {
        var options = new BlazorWasmPortfolioGhAction.Services.Trading.TradingApiOptions();
        configuration.GetSection(TradingApiSection).Bind(options);
        services.AddSingleton(options);

        services.AddSingleton(sp =>
            new BlazorWasmPortfolioGhAction.Services.Trading.TradingEndpointResolver(
                sp.GetRequiredService<BlazorWasmPortfolioGhAction.Services.Trading.TradingApiOptions>()));

        // Proxy HttpClient — no BaseAddress (absolute URLs only for external services).
        services.AddHttpClient(TradingApiClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        });

        services.AddHttpClient(VnMarketClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Referer", "https://www.vndirect.com.vn/");
        });

        services.AddHttpClient(VnCafeFClientName, client =>
        {
            client.Timeout = TimeSpan.FromSeconds(20);
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0");
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept", "application/json");
        });

        var vnOptions = new BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnDeskOptions();
        configuration.GetSection("VnDesk").Bind(vnOptions);
        services.AddSingleton(vnOptions);

        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnDeskDataService>();

        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.IVnMarketClient,
            BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnMarketClient>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.IVnDeskStore,
            BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnDeskStore>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.IndicatorService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnScreenerService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnSectorService>();
        services.AddSingleton<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnStrengthService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.WatchlistScorer>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.PositionService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.BacktestService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.SectorQuantService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.MoneyFlowScanService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.IVnFundamentalsClient,
            BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.VnFundamentalsClient>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.MarketContextService>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.VnDesk.TradeScoreService>();

        var brokerOptions = new BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerOptions();
        configuration.GetSection("Gemini").Bind(brokerOptions);
        services.AddSingleton(brokerOptions);
        services.AddHttpClient<BlazorWasmPortfolioGhAction.Services.Trading.Broker.IBrokerAuthService,
            BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerAuthService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        services.AddHttpClient<BlazorWasmPortfolioGhAction.Services.Trading.Broker.IBrokerApiClient,
            BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(90);
        });
        services.AddHttpClient<BlazorWasmPortfolioGhAction.Services.Trading.Tcbs.ITcbsApiClient,
            BlazorWasmPortfolioGhAction.Services.Trading.Tcbs.TcbsApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(45);
        });
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.Broker.IBrokerDeskStore,
            BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerDeskStore>();
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.Broker.IBrokerGeminiClient,
            BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerGeminiClient>(sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var http = factory.CreateClient(nameof(BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerGeminiClient));
            var config = sp.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
            var auth = sp.GetRequiredService<BlazorWasmPortfolioGhAction.Services.Trading.Broker.IBrokerAuthService>();
            var L = sp.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<BlazorWasmPortfolioGhAction.Resources.SharedResources>>();
            var logger = sp.GetRequiredService<ILogger<BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerGeminiClient>>();
            return new BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerGeminiClient(http, config, auth, L, logger);
        });
        services.AddHttpClient(nameof(BlazorWasmPortfolioGhAction.Services.Trading.Broker.BrokerGeminiClient), client =>
        {
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.ITradingApiClient,
            BlazorWasmPortfolioGhAction.Services.Trading.TradingApiClient>(sp =>
        {
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var http = factory.CreateClient(TradingApiClientName);
            var endpoints = sp.GetRequiredService<BlazorWasmPortfolioGhAction.Services.Trading.TradingEndpointResolver>();
            var logger = sp.GetRequiredService<ILogger<BlazorWasmPortfolioGhAction.Services.Trading.TradingApiClient>>();
            return new BlazorWasmPortfolioGhAction.Services.Trading.TradingApiClient(http, endpoints, logger);
        });

        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Trading.IPriceAlertService,
            BlazorWasmPortfolioGhAction.Services.Trading.PriceAlertService>();

        services.AddHttpClient<BlazorWasmPortfolioGhAction.Services.Toeic.IToeicHistoryClient,
            BlazorWasmPortfolioGhAction.Services.Toeic.ToeicHistoryClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });
        services.AddScoped<BlazorWasmPortfolioGhAction.Services.Toeic.IDailyVocabService,
            BlazorWasmPortfolioGhAction.Services.Toeic.DailyVocabService>();
        services.AddHttpClient<BlazorWasmPortfolioGhAction.Services.Toeic.IToeicProgressSyncService,
            BlazorWasmPortfolioGhAction.Services.Toeic.ToeicProgressSyncService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
        });

        return services;
    }
}