using System.Text.Json.Serialization;

namespace TradingEngine.Contracts.OrderEntry;

public enum OrderSide
{
    Buy = 1,
    Sell = 2
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(SubmitOrderRequest), "submit")]
[JsonDerivedType(typeof(ModifyOrderRequest), "modify")]
[JsonDerivedType(typeof(CancelOrderRequest), "cancel")]
public abstract record OrderRequest(long ClientRequestId, int InstrumentId);

public sealed record SubmitOrderRequest(
    long ClientRequestId,
    int InstrumentId,
    OrderSide Side,
    decimal LimitPrice,
    int Quantity,
    bool PostOnly)
    : OrderRequest(ClientRequestId, InstrumentId);

public sealed record ModifyOrderRequest(
    long ClientRequestId,
    int InstrumentId,
    long OrderId,
    decimal LimitPrice,
    int NewRemainingQuantity,
    bool PostOnly)
    : OrderRequest(ClientRequestId, InstrumentId);

public sealed record CancelOrderRequest(
    long ClientRequestId,
    int InstrumentId,
    long OrderId)
    : OrderRequest(ClientRequestId, InstrumentId);