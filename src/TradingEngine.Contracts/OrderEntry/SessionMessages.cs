namespace TradingEngine.Contracts.OrderEntry;

public sealed class LogonRequest(string token)
{
    public string Token { get; } = token;
}

public sealed record InstrumentDefinition(
    int Id,
    string Symbol,
    decimal TickSize,
    int LotSize);

public sealed record LogonResponse(
    string? TraderId,
    IReadOnlyList<InstrumentDefinition> Instruments);