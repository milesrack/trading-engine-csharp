namespace TradingEngine.Contracts.OrderEntry;

public sealed class LogonRequest(string token)
{
    public string Token { get; } = token;
}

public sealed record LogonResponse(string? TraderId);