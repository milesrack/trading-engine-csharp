using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TradingEngine.Server;
using TradingEngine.Server.Configuration;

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
    .ValidateOnStart();

builder.Services.AddHostedService<TradingEngineServer>();

using var host = builder.Build();

await host.RunAsync();