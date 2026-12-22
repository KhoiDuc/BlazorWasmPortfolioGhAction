namespace BlazorWasmPortfolioGhAction.Services.Trading.Broker;

public interface IBrokerAuthService
{
    Task<(bool Ok, string? Error)> LoginAsync(string username, string password, CancellationToken ct = default);
    Task LogoutAsync();
    Task<string?> GetTokenAsync();
    Task<string?> GetUsernameAsync();
}
