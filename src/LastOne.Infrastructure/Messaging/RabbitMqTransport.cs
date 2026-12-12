using LastOne.Application.Contracts;
using LastOne.Application.Ports;
using LastOne.Application.Transport;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using RabbitMQ.Client.Exceptions;

namespace LastOne.Infrastructure.Messaging;

/// <summary>
/// The full setup's transport. One durable topic exchange; each marketplace has a durable queue bound to its own
/// verdicts (<c>verdict.carsi</c>) and to stock broadcasts (<c>stock.all</c>). Publishes wait for the broker's
/// confirm and messages are persistent, so "published" means the broker has it. Consumers acknowledge after
/// their handler succeeds; a failed handler's message is delivered again.
/// </summary>
public sealed class RabbitMqTransport(Uri uri, string exchange = "lastone.merkez.events") : IMessageTransport, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _publisher;

    public async ValueTask PublishAsync(MerkezEvent message, CancellationToken cancellationToken)
    {
        var routingKey = message.Recipient is { } recipient ? $"verdict.{Routing.SubscriberName(recipient)}" : "stock.all";
        var properties = new BasicProperties
        {
            Persistent = true,
            MessageId = message.EventId.ToString(),
            ContentType = "application/json",
        };
        var body = System.Text.Encoding.UTF8.GetBytes(EventJson.Serialize(message));

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await PublisherAsync(cancellationToken);
            await channel.BasicPublishAsync(exchange, routingKey, mandatory: false, properties, body, cancellationToken);
        }
        catch (Exception ex) when (ex is BrokerUnreachableException or AlreadyClosedException
                                       or OperationInterruptedException or PublishException
                                       or System.Net.Sockets.SocketException)
        {
            await ResetAsync();
            throw new TransportUnavailableException("RabbitMQ did not accept the message.", ex);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IAsyncDisposable> SubscribeAsync(
        string subscriber,
        Func<MerkezEvent, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        // Consumers get their own connection: a publish failure resets the publishing one without stopping them.
        var connection = await NewConnectionAsync($"lastone.{subscriber}", cancellationToken);
        var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        var queue = $"lastone.{subscriber}";
        await channel.QueueDeclareAsync(queue, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue, exchange, $"verdict.{subscriber}", cancellationToken: cancellationToken);
        await channel.QueueBindAsync(queue, exchange, "stock.*", cancellationToken: cancellationToken);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 32, global: false, cancellationToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try
            {
                await handler(EventJson.Deserialize(delivery.Body.Span), cancellationToken);
                await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, cancellationToken);
            }
        };
        var tag = await channel.BasicConsumeAsync(queue, autoAck: false, consumer, cancellationToken);
        return new Subscription(connection, channel, tag);
    }

    /// <summary>Removes a subscriber's queue (tests start from an empty queue).</summary>
    public async Task PurgeAsync(string subscriber, CancellationToken cancellationToken)
    {
        await using var connection = await NewConnectionAsync("lastone.admin", cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);
        await channel.QueueDeleteAsync($"lastone.{subscriber}", cancellationToken: cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _gate.Dispose();
    }

    private async Task<IChannel> PublisherAsync(CancellationToken cancellationToken)
    {
        if (_publisher is { IsOpen: true })
        {
            return _publisher;
        }

        var connection = await PublisherConnectionAsync(cancellationToken);
        _publisher = await connection.CreateChannelAsync(
            new CreateChannelOptions(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true),
            cancellationToken);
        await _publisher.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true, cancellationToken: cancellationToken);
        return _publisher;
    }

    private async Task<IConnection> PublisherConnectionAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        _connection = await NewConnectionAsync("lastone.publisher", cancellationToken);
        return _connection;
    }

    private Task<IConnection> NewConnectionAsync(string name, CancellationToken cancellationToken) =>
        new ConnectionFactory { Uri = uri, ClientProvidedName = name }.CreateConnectionAsync(cancellationToken);

    private async Task ResetAsync()
    {
        try
        {
            if (_publisher is not null)
            {
                await _publisher.DisposeAsync();
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }
        }
        catch (Exception)
        {
            // already broken; the next publish reconnects
        }

        _publisher = null;
        _connection = null;
    }

    private sealed class Subscription(IConnection connection, IChannel channel, string consumerTag) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            if (channel.IsOpen)
            {
                await channel.BasicCancelAsync(consumerTag);
                await channel.CloseAsync();
            }

            await channel.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
