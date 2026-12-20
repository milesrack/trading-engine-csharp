using System.Formats.Asn1;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TradingEngine.Server.Configuration;

namespace TradingEngine.Server.Logging;

internal sealed class FileLoggerProvider : ILoggerProvider, IAsyncDisposable
{
    private readonly Channel<LogEntry> _queue;
    private readonly int _batchSize;
    private readonly Task _writerTask;
    private long _dropped;

    public FileLoggerProvider(IOptions<FileLoggerOptions> options)
    {
        var settings = options.Value;
        _batchSize = settings.BatchSize;

        _queue = Channel.CreateBounded<LogEntry>(
            new BoundedChannelOptions(settings.QueueCapacity) { SingleReader = true });

        var directory = Path.GetFullPath(settings.DirectoryPath, AppContext.BaseDirectory);
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, $"{settings.FilePrefix}-{Environment.ProcessId}.log");

        var writer = new StreamWriter(path, new FileStreamOptions
        {
           Mode = FileMode.Append,
           Access = FileAccess.Write,
           Share = FileShare.Read,
           Options = FileOptions.Asynchronous
        });

        _writerTask = WriteAsync(writer);
    }

    public ILogger CreateLogger(string categoryName) =>
        new FileLogger(categoryName, this);

    internal void Enqueue(LogEntry entry)
    {
        if (!_queue.Writer.TryWrite(entry))
            Interlocked.Increment(ref _dropped);
    }

    private async Task WriteAsync(StreamWriter writer)
    {
        try
        {
            await using var output = writer;

            var reader = _queue.Reader;

            while (await reader.WaitToReadAsync())
            {
                var count = 0;

                while (count < _batchSize && reader.TryRead(out var entry))
                {
                    await output.WriteLineAsync(JsonSerializer.Serialize(entry));
                    count++;
                }

                await output.FlushAsync();
            }
        }
        catch (IOException error)
        {
            _queue.Writer.TryComplete(error);
            Console.Error.WriteLine($"File logging failed: {error}");
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        _queue.Writer.TryComplete();

        await _writerTask;

        if (_dropped > 0)
            Console.Error.WriteLine($"Dropped {_dropped} file log entries.");
    }

    public void Dispose() =>
        DisposeAsync().AsTask().GetAwaiter().GetResult();
}