using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using TradingEngine.Contracts.OrderEntry;
using TradingEngine.Core;
using TradingEngine.Server;
using TradingEngine.Server.Configuration;
using TradingEngine.Server.Logging;
using TradingEngine.Server.OrderEntry;

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory
});

builder.Services.AddOptions<OrderEntryOptions>()
    .BindConfiguration(OrderEntryOptions.SectionName)
    .Validate(
        options => options.Port is >= 1 and <= 65535,
        "OrderEntry:Port must be between 1 and 65535.")
    .Validate(
        options => Uri.CheckHostName(options.Host) != UriHostNameType.Unknown,
        "OrderEntry:Host must be a valid hostname or IP address.")
    .Validate(
        options => options.MaxSessions > 0,
        "OrderEntry:MaxSessions must be positive.")
    .Validate(
        options => options.QueueCapacity > 0,
        "OrderEntry:QueueCapacity must be positive")
    .Validate(
        options => options.OutboundCapacity > 0,
        "OrderEntry:OutboundCapacity must be positive.")
    .Validate(
        options => options.LogonTimeout >= TimeSpan.FromMilliseconds(1)
            && options.LogonTimeout <= TimeSpan.FromMilliseconds(uint.MaxValue - 1),
        "OrderEntry:LogonTimeout must be between 1 and 4294967294 milliseconds.")
    .ValidateOnStart();

builder.Services.AddOptions<FileLoggerOptions>()
    .BindConfiguration(FileLoggerOptions.SectionName)
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.DirectoryPath),
        "FileLogger:DirectoryPath must not be empty.")
    .Validate(
        options => !string.IsNullOrWhiteSpace(options.FilePrefix)
            && options.FilePrefix.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'),
        "FileLogger:FilePrefix must contain only ASCII letters, digits, hyphens, or underscores.")
    .Validate(
        options => options.QueueCapacity > 0,
        "FileLogger:QueueCapacity must be positive.")
    .Validate(options => options.BatchSize > 0,
        "FileLogger:BatchSize must be positive.")
    .ValidateOnStart();

var instruments = InstrumentConfiguration.Load(builder.Configuration);
builder.Services.AddSingleton(new MatchingEngine(instruments));

builder.Services.AddSingleton<IReadOnlyList<InstrumentDefinition>>(
    instruments.Select(i => new InstrumentDefinition(i.Id, i.Symbol, i.TickSize, i.LotSize))
        .ToArray());

builder.Services.AddSingleton<ILoggerProvider, FileLoggerProvider>();
builder.Services.AddSingleton<TraderDirectory>();
builder.Services.AddHostedService<TradingEngineServer>();

var host = builder.Build();

await host.RunAsync();