using System.Net.Sockets;
using System.Text.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using TradingEngine.Client;
using TradingEngine.Client.Configuration;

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
        options => options.ConnectionTimeout >= TimeSpan.FromMilliseconds(1)
            && options.ConnectionTimeout <= TimeSpan.FromMilliseconds(uint.MaxValue - 1),
        "OrderEntry:ConnectionTimeout must be between 1 and 4294967294 milliseconds.")
    .Validate(
        options => options.ShutdownTimeout >= TimeSpan.FromMilliseconds(1)
            && options.ShutdownTimeout <= TimeSpan.FromMilliseconds(uint.MaxValue - 1),

        "OrderEntry:ShutdownTimeout must be between 1 and 4294967294 milliseconds.")
    .ValidateOnStart();

var token = Environment.GetEnvironmentVariable("TRADING_ENGINE_TOKEN");

if (string.IsNullOrWhiteSpace(token))
{
    Console.Error.WriteLine("Set TRADING_ENGINE_TOKEN before starting the client.");
    return 1;
}

builder.Services.AddSingleton<OrderEntryClient>();

using var host = builder.Build();

try
{
    _ = host.Services.GetRequiredService<IOptions<OrderEntryOptions>>().Value;
}
catch (Exception ex) when (ex is OptionsValidationException or InvalidOperationException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

await host.StartAsync();

var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
var stoppingToken = lifetime.ApplicationStopping;

try
{
    var client = host.Services.GetRequiredService<OrderEntryClient>();

    await client.RunAsync(token, stoppingToken);
    return 0;
}
catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
{
    return 0;
}
catch (Exception ex) when (ex is SocketException or IOException or TimeoutException
    or UnauthorizedAccessException or InvalidDataException or JsonException or NotSupportedException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
finally
{
    await host.StopAsync();
}