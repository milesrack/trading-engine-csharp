namespace TradingEngine.Core.Orders;

public enum RejectionReason
{
    InstrumentNotFound = 1,
    InvalidSide,
    InvalidPrice,
    InvalidQuantity,
    OrderNotFound,
    NoChanges,
    WouldTrade
}