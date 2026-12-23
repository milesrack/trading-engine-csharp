namespace TradingEngine.Server.Configuration;

internal sealed class OrderEntryOptions
{
    public const string SectionName = "OrderEntry";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 50051;
    public int MaxSessions { get; set; } = 64;
    public int QueueCapacity { get; set; } = 1024;
    public int OutboundCapacity { get; set; } = 256;
    public TimeSpan LogonTimeout { get; set; } = TimeSpan.FromSeconds(10);
}