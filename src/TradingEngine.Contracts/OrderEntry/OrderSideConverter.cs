using System.Text.Json;
using System.Text.Json.Serialization;

namespace TradingEngine.Contracts.OrderEntry;

internal sealed class OrderSideConverter : JsonConverter<OrderSide>
{
    public override OrderSide Read(
        ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        return reader.TokenType != JsonTokenType.String
            ? throw new JsonException("Expected an order side string.")
            : reader.GetString() switch
            {
                "buy" => OrderSide.Buy,
                "sell" => OrderSide.Sell,
                _ => throw new JsonException("Unknown order side.")
            };
    }

    public override void Write(
        Utf8JsonWriter writer, OrderSide value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value switch
        {
            OrderSide.Buy => "buy",
            OrderSide.Sell => "sell",
            _ => throw new JsonException("Unknown order side.")
        });
    }
}