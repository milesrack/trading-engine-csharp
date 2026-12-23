using TradingEngine.Contracts.OrderEntry;
using TradingEngine.Core;
using TradingEngine.Core.Orders;
using TradingEngine.Core.Trades;

namespace TradingEngine.Server.OrderEntry;

internal sealed class OrderRequestHandler(MatchingEngine engine)
{
    public (OrderResponseMessage Response, IReadOnlyList<Trade> Trades) Handle(
        RequestContext context, OrderRequest request)
    {
        var (response, trades) = Dispatch(context, request);
        return (ToMessage(request, response), trades);
    }

    private (OrderResponse Response, IReadOnlyList<Trade> Trades) Dispatch(
        RequestContext context, OrderRequest request)
    {
        switch (request)
        {
            case SubmitOrderRequest submit:
                {
                    var side = submit.Side switch
                    {
                        OrderSide.Buy => Side.Buy,
                        OrderSide.Sell => Side.Sell,
                        _ => throw new ArgumentOutOfRangeException(nameof(request))
                    };

                    var order = new NewOrder(submit.InstrumentId, side, submit.LimitPrice, submit.Quantity);

                    return submit.PostOnly
                        ? (engine.SubmitPostOnly(context, order), [])
                        : engine.SubmitLimit(context, order);
                }

            case ModifyOrderRequest modify:
                {
                    var key = new OrderKey(modify.InstrumentId, modify.OrderId);
                    var order = new ModifyOrder(key, modify.LimitPrice, modify.NewRemainingQuantity);

                    return modify.PostOnly
                        ? (engine.ModifyPostOnly(context, order), [])
                        : engine.ModifyLimit(context, order);
                }

            case CancelOrderRequest cancel:
                {
                    var key = new OrderKey(cancel.InstrumentId, cancel.OrderId);
                    return (engine.Cancel(context, new CancelOrder(key)), []);
                }

            default:
                throw new ArgumentOutOfRangeException(nameof(request));
        }
    }

    private static OrderResponseMessage ToMessage(OrderRequest request, OrderResponse response) =>
        response switch
        {
            OrderAccepted accepted => new OrderAcceptedMessage(
                accepted.Timestamp,
                accepted.Key.InstrumentId,
                request.ClientRequestId,
                accepted.Key.OrderId,
                accepted.Side switch
                {
                    Side.Buy => OrderSide.Buy,
                    Side.Sell => OrderSide.Sell,
                    _ => throw new ArgumentOutOfRangeException(nameof(response))
                },
                accepted.PriceTicks,
                accepted.InitialQuantity),

            OrderModified modified => new OrderModifiedMessage(
                modified.Timestamp,
                modified.Key.InstrumentId,
                request.ClientRequestId,
                modified.Key.OrderId,
                modified.PriceTicks,
                modified.NewRemainingQuantity),

            OrderCancelled cancelled => new OrderCancelledMessage(
                cancelled.Timestamp,
                cancelled.Key.InstrumentId,
                request.ClientRequestId,
                cancelled.Key.OrderId,
                cancelled.CancelledQuantity),

            OrderRejected rejected => new OrderRejectedMessage(
                rejected.Timestamp,
                request.InstrumentId,
                request.ClientRequestId,
                ToReasonCode(rejected.Reason)),

            _ => throw new ArgumentOutOfRangeException(nameof(response))
        };

    private static string ToReasonCode(RejectionReason reason) =>
        reason switch
        {
            RejectionReason.InstrumentNotFound => "instrumentNotFound",
            RejectionReason.InvalidSide => "invalidSide",
            RejectionReason.InvalidPrice => "invalidPrice",
            RejectionReason.InvalidQuantity => "invalidQuantity",
            RejectionReason.OrderNotFound => "orderNotFound",
            RejectionReason.NoChanges => "noChanges",
            RejectionReason.WouldTrade => "wouldTrade",
            _ => throw new ArgumentOutOfRangeException(nameof(reason))
        };
}