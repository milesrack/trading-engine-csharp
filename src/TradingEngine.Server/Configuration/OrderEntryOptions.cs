namespace TradingEngine.Server.Configuration;

internal sealed class OrderEntryOptions
{
    public const string SectionName = "OrderEntry";

    public string? Host { get; set; }
    public int Port { get; set; }
}