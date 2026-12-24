using System.Net;

namespace TradingEngine.Contracts.OrderEntry;

public static class OrderEntryEndpoint
{
    public static async Task<IPEndPoint> ResolveAsync(
        string host, int port, CancellationToken cancellationToken)
    {
        var address = await ResolveAddressAsync(host, cancellationToken);

        if (!IPAddress.IsLoopback(address))
            throw new InvalidOperationException(
                "Unencrypted order entry requires a loopback address.");

        return new IPEndPoint(address, port);
    }

    private static async Task<IPAddress> ResolveAddressAsync(
        string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var address))
            return address;

        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            return IPAddress.Loopback;

        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);

        if (addresses.Length != 1)
            throw new InvalidOperationException(
                $"Order entry host '{host}' must resolve to a single address. Configure an explicit IP address.");

        return addresses[0];
    }
}