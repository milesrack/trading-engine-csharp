using System.Text.Json.Serialization;

namespace TradingEngine.Contracts.OrderEntry;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(OrderAcceptedMessage), "accepted")]
[JsonDerivedType(typeof(OrderModifiedMessage), "modified")]
[JsonDerivedType(typeof(OrderCancelledMessage), "cancelled")]
[JsonDerivedType(typeof(OrderRejectedMessage), "rejected")]
[JsonDerivedType(typeof(ExecutionMessage), "execution")]
public abstract record ServerMessage(DateTimeOffset Timestamp, int InstrumentId);

public abstract record OrderResponseMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long ClientRequestId)
    : ServerMessage(Timestamp, InstrumentId);

public sealed record OrderAcceptedMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long ClientRequestId,
    long OrderId,
    OrderSide Side,
    long PriceTicks,
    int InitialQuantity)
    : OrderResponseMessage(Timestamp, InstrumentId, ClientRequestId);

public sealed record OrderModifiedMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long ClientRequestId,
    long OrderId,
    long PriceTicks,
    int NewRemainingQuantity)
    : OrderResponseMessage(Timestamp, InstrumentId, ClientRequestId);

public sealed record OrderCancelledMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long ClientRequestId,
    long OrderId,
    int CancelledQuantity)
    : OrderResponseMessage(Timestamp, InstrumentId, ClientRequestId);

public sealed record OrderRejectedMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long ClientRequestId,
    string Reason)
    : OrderResponseMessage(Timestamp, InstrumentId, ClientRequestId);

public sealed record ExecutionMessage(
    DateTimeOffset Timestamp,
    int InstrumentId,
    long TradeId,
    long OrderId,
    long PriceTicks,
    int Quantity)
    : ServerMessage(Timestamp, InstrumentId);