using System.Globalization;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Client.Commands;

internal static class OrderCommandParser
{
    public static (OrderCommand? Command, string? Error) Parse(string line)
    {
        var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return (null, null);

        var verb = parts[0].ToLowerInvariant();
        var args = parts.AsSpan(1);
        var postOnly = !args.IsEmpty && args[^1] == "--post-only";

        if (postOnly)
            args = args[..^1];

        if (!args.IsEmpty && args[0].StartsWith("--", StringComparison.Ordinal))
            return (null, "Expected an instrument symbol.");

        switch (verb)
        {
            case "buy":
            case "sell":
                {
                    if (args is not [var symbol, var quantity, var price])
                        return (null, "Usage: buy|sell SYMBOL QUANTITY PRICE [--post-only]");

                    if (!TryQuantity(quantity, out var size))
                        return (null, "Quantity must be a positive integer.");

                    if (!TryPrice(price, out var limit))
                        return (null, "Invalid limit price.");

                    var side = verb == "buy" ? OrderSide.Buy : OrderSide.Sell;
                    return (new SubmitCommand(symbol.ToUpperInvariant(), side, size, limit, postOnly), null);
                }
            case "modify":
                {
                    if (args is not [var symbol, var id, var newPrice, var remaining])
                        return (null, "Usage: modify SYMBOL ORDER_ID PRICE REMAINING_QUANTITY [--post-only]");

                    if (!TryOrderId(id, out var orderId))
                        return (null, "Order ID must be a positive integer.");

                    if (!TryPrice(newPrice, out var newLimit))
                        return (null, "Invalid limit price.");

                    if (!TryQuantity(remaining, out var newSize))
                        return (null, "Remaining quantity must be a positive integer.");

                    return (new ModifyCommand(symbol.ToUpperInvariant(), orderId, newLimit, newSize, postOnly), null);
                }
            case "cancel":
                {
                    if (postOnly || args is not [var symbol, var id])
                        return (null, "Usage: cancel SYMBOL ORDER_ID");

                    if (!TryOrderId(id, out var orderId))
                        return (null, "Order ID must be a positive integer.");

                    return (new CancelCommand(symbol.ToUpperInvariant(), orderId), null);
                }
            default:
                return (null, $"Unknown order command '{parts[0]}'.");
        }
    }

    private static bool TryOrderId(string text, out long value) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
        && value > 0;

    private static bool TryQuantity(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
        && value > 0;

    private static bool TryPrice(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value)
        && value > 0
        && text.Length <= (text.Contains('.') ? 29 : 28);
}