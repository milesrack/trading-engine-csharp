using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal sealed record QueuedRequest(Guid SessionId, string TraderId, OrderRequest Request)
{
    private readonly TaskCompletionSource<OrderResponseMessage> _completion =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<OrderResponseMessage> Response => _completion.Task;

    public void Complete(OrderResponseMessage response) => _completion.SetResult(response);
}