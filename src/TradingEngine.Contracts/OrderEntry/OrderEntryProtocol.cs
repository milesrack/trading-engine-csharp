using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TradingEngine.Contracts.OrderEntry;

public static class OrderEntryProtocol
{
    private const int HeaderSize = sizeof(int);
    private const int MaxPayloadSize = 16 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        Converters = { new OrderSideConverter() }
    };

    public static Task WriteLogonAsync(
        Stream stream, LogonRequest request, CancellationToken cancellationToken) =>
        WriteAsync(stream, request, cancellationToken);

    public static Task<LogonRequest?> ReadLogonAsync(
        Stream stream, CancellationToken cancellationToken) =>
        ReadAsync<LogonRequest>(stream, cancellationToken);

    public static Task WriteLogonResponseAsync(
        Stream stream, LogonResponse response, CancellationToken cancellationToken) =>
        WriteAsync(stream, response, cancellationToken);

    public static Task<LogonResponse?> ReadLogonResponseAsync(
        Stream stream, CancellationToken cancellationToken) =>
        ReadAsync<LogonResponse>(stream, cancellationToken);

    public static Task WriteRequestAsync(
        Stream stream, OrderRequest request, CancellationToken cancellationToken) =>
        WriteAsync(stream, request, cancellationToken);

    public static Task WriteMessageAsync(
        Stream stream, ServerMessage message, CancellationToken cancellationToken) =>
        WriteAsync(stream, message, cancellationToken);

    public static Task<OrderRequest?> ReadRequestAsync(
        Stream stream, CancellationToken cancellationToken) =>
        ReadAsync<OrderRequest>(stream, cancellationToken);

    public static Task<ServerMessage?> ReadMessageAsync(
        Stream stream, CancellationToken cancellationToken) =>
        ReadAsync<ServerMessage>(stream, cancellationToken);

    private static async Task WriteAsync<T>(
        Stream stream, T message, CancellationToken cancellationToken) where T : class
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(message);

        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(message, Options);

        if (payload.Length > MaxPayloadSize)
            throw new InvalidDataException("Order entry message is too large.");

        byte[] header = new byte[HeaderSize];
        BinaryPrimitives.WriteInt32BigEndian(header, payload.Length);

        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(payload, cancellationToken);
    }

    private static async Task<T?> ReadAsync<T>(
        Stream stream, CancellationToken cancellationToken) where T : class
    {
        ArgumentNullException.ThrowIfNull(stream);

        byte[] header = new byte[HeaderSize];

        int count = await stream.ReadAtLeastAsync(
            header, HeaderSize, throwOnEndOfStream: false, cancellationToken);

        if (count == 0)
            return null;

        if (count != HeaderSize)
            throw new EndOfStreamException("Incomplete order entry header.");

        int length = BinaryPrimitives.ReadInt32BigEndian(header);

        if (length is <= 0 or > MaxPayloadSize)
            throw new InvalidDataException($"Invalid order entry payload length {length}.");

        byte[] payload = new byte[length];
        await stream.ReadExactlyAsync(payload, cancellationToken);

        return JsonSerializer.Deserialize<T>(payload, Options)
            ?? throw new JsonException("An order entry message cannot be null.");
    }
}