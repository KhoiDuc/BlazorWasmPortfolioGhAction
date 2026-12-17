using System.Text.Json;

namespace BlazorWasmPortfolioGhAction.Services.Auth;

public static class JwtExpiry
{
    /// <summary>
    /// A JWT whose "exp" claim is in the past (or that is malformed) counts as expired,
    /// so the admin/wiki UI does not stay open after the token expires. No "exp" means no expiry.
    /// </summary>
    public static bool IsExpired(string token, DateTimeOffset? now = null)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return true;
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
            if (!doc.RootElement.TryGetProperty("exp", out var exp)) return false;
            var seconds = exp.ValueKind == JsonValueKind.Number
                ? exp.GetInt64()
                : long.TryParse(exp.GetString(), out var parsed) ? parsed : 0;
            if (seconds <= 0) return true;
            return DateTimeOffset.FromUnixTimeSeconds(seconds) <= (now ?? DateTimeOffset.UtcNow);
        }
        catch
        {
            return true;
        }
    }
}
