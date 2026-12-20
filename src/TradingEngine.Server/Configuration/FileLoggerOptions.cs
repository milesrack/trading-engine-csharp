namespace TradingEngine.Server.Configuration;

internal sealed class FileLoggerOptions
{
    public const string SectionName = "FileLogger";

    public string DirectoryPath { get; set; } = "logs";
    public string FilePrefix { get; set; } = "server";
    public int QueueCapacity { get; set; } = 4096;
    public int BatchSize { get; set; } = 64;
}