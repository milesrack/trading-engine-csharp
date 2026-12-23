using Microsoft.Extensions.Configuration;

namespace TradingEngine.Server.OrderEntry;

internal sealed class TraderDirectory
{
    private const string SectionName = "Traders";
    private readonly Dictionary<string, string> _traders = new(StringComparer.Ordinal);

    public TraderDirectory(IConfiguration configuration)
    {
        foreach (var entry in configuration.GetRequiredSection(SectionName).GetChildren())
        {
            var token = entry.Value;

            if (token is not { Length: 64 } || !token.All(char.IsAsciiHexDigit))
                throw new InvalidOperationException($"Expected a 64-character hex token for {entry.Key}.");

            if (!_traders.TryAdd(token, entry.Key))
                throw new InvalidOperationException("Each trader must have a distinct token.");
        }

        if (_traders.Count == 0)
            throw new InvalidOperationException("At least one trader is required.");
    }

    public string? Authenticate(string token) => _traders.GetValueOrDefault(token);
}