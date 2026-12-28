namespace TradingEngine.Client.Configuration;

internal sealed class OrderEntryOptions
{
    public const string SectionName = "OrderEntry";

    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 50051;
    public TimeSpan ConnectionTimeout { get; set; } = TimeSpan.FromSeconds(10);
    public TimeSpan ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(3);
}