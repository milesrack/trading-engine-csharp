using System.Threading.Channels;

using TradingEngine.Contracts.OrderEntry;

namespace TradingEngine.Server.OrderEntry;

internal sealed class SessionOutbox(int capacity)
{
    private readonly Channel<ServerMessage> _messages = Channel.CreateBounded<ServerMessage>(
        new BoundedChannelOptions(capacity)
        {
            SingleReader = true,
            SingleWriter = true,
            FullMode = BoundedChannelFullMode.Wait
        });

    private readonly TaskCompletionSource _overflow =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Guid SessionId { get; } = Guid.NewGuid();
    public Task Overflow => _overflow.Task;

    public void Post(ServerMessage message)
    {
        if (!Overflow.IsCompleted && !_messages.Writer.TryWrite(message))
            _overflow.TrySetResult();
    }

    public async Task WriteToAsync(Stream stream, CancellationToken cancellationToken)
    {
        await foreach (var message in _messages.Reader.ReadAllAsync(cancellationToken))
            await OrderEntryProtocol.WriteMessageAsync(stream, message, cancellationToken);
    }
}