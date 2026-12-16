using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BlazorWasmPortfolioGhAction.Services.Trading.Broker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BlazorWasmPortfolioGhAction.Services.Toeic;

public sealed class ToeicProgressSnapshot
{
    public List<string> LearnedWords { get; set; } = new();
    public Dictionary<string, SrsEntry> Srs { get; set; } = new();
    public Dictionary<string, int> GrammarAnswers { get; set; } = new();
    public JsonElement MockHistory { get; set; }
    public List<string> ActivityDays { get; set; } = new();
}

public sealed class ToeicSyncResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
}

public interface IToeicProgressSyncService
{
    Task<ToeicSyncResult> PushAsync(ToeicProgressSnapshot snapshot, CancellationToken ct = default);
}

public sealed class ToeicProgressSyncService : IToeicProgressSyncService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly IBrokerAuthService _auth;
    private readonly ILogger<ToeicProgressSyncService> _logger;

    public ToeicProgressSyncService(
        HttpClient http,
        IConfiguration config,
        IBrokerAuthService auth,
        ILogger<ToeicProgressSyncService> logger)
    {
        _http = http;
        _config = config;
        _auth = auth;
        _logger = logger;
    }

    private string? BaseUrl => _config["BrokerApi:BaseUrl"]?.Trim().TrimEnd('/');

    public async Task<ToeicSyncResult> PushAsync(ToeicProgressSnapshot snapshot, CancellationToken ct = default)
    {
        var baseUrl = BaseUrl;
        if (string.IsNullOrWhiteSpace(baseUrl))
            return new ToeicSyncResult { Ok = false, Message = "Chưa cấu hình BrokerApi:BaseUrl." };

        var token = await _auth.GetTokenAsync();
        if (string.IsNullOrWhiteSpace(token))
            return new ToeicSyncResult { Ok = false, Message = "Cần đăng nhập Broker để đồng bộ tiến độ lên server." };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/api/toeic/progress");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            request.Content = JsonContent.Create(new
            {
                learnedWords = snapshot.LearnedWords,
                srs = snapshot.Srs,
                grammarAnswers = snapshot.GrammarAnswers,
                mockHistory = snapshot.MockHistory,
                activityDays = snapshot.ActivityDays,
                syncedAt = DateTime.UtcNow
            });

            using var resp = await _http.SendAsync(request, ct);
            if (!resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync(ct);
                return new ToeicSyncResult
                {
                    Ok = false,
                    Message = $"Server chưa hỗ trợ đồng bộ tiến độ (HTTP {(int)resp.StatusCode}). Tiến độ vẫn được lưu trên máy này. {Trim(body)}"
                };
            }

            return new ToeicSyncResult { Ok = true, Message = "Đã đồng bộ tiến độ TOEIC lên Broker API." };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "POST /api/toeic/progress failed");
            return new ToeicSyncResult { Ok = false, Message = $"Đồng bộ thất bại: {ex.Message}" };
        }
    }

    private static string Trim(string? body) =>
        string.IsNullOrWhiteSpace(body) ? "" : body.Length > 160 ? body[..160] : body;
}
