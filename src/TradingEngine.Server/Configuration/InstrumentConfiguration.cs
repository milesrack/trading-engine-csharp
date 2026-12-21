using Microsoft.Extensions.Configuration;

using TradingEngine.Core.Instruments;

namespace TradingEngine.Server.Configuration;

internal static class InstrumentConfiguration
{
    private const string SectionName = "Instruments";

    public static IReadOnlyList<Instrument> Load(IConfiguration configuration)
    {
        var section = configuration.GetRequiredSection(SectionName);
        var instruments = new List<Instrument>();
        var symbols = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in section.GetChildren())
        {
            var instrument = entry.Get<Instrument>(
                options => options.ErrorOnUnknownConfiguration = true)
                ?? throw new InvalidOperationException($"Invalid instrument at {entry.Path}.");

            if (!symbols.Add(instrument.Symbol))
                throw new InvalidOperationException($"Duplicate instrument symbol {instrument.Symbol}.");

            instruments.Add(instrument);
        }

        return instruments;
    }
}