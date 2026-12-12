using System.Collections.Concurrent;
using System.Threading.Channels;
using LastOne.Application.Contracts;
using LastOne.Application.Ports;

namespace LastOne.Application.Transport;

/// <summary>
/// The single-process transport: one queue per subscriber, delivery at least once (a handler that throws gets
/// the message again). <see cref="IsDown"/> lets a test stand in for a broker outage.
/// </summary>
public sealed class InMemoryTransport : IMessageTransport
{
    private readonly ConcurrentDictionary<string, Channel<MerkezEvent>> _queues = new();

    public bool IsDown { get; set; }

    public ValueTask PublishAsync(MerkezEvent message, CancellationToken cancellationToken)
    {
        if (IsDown)
        {
            throw new TransportUnavailableException("The in-memory transport is switched off.");
        }

        foreach (var (subscriber, queue) in _queues)
        {
            if (Routing.IsFor(message, subscriber))
            {
                queue.Writer.TryWrite(message);
            }
        }

        return ValueTask.CompletedTask;
    }

    public Task<IAsyncDisposable> SubscribeAsync(
        string subscriber,
        Func<MerkezEvent, CancellationToken, Task> handler,
        CancellationToken cancellationToken)
    {
        var queue = _queues.GetOrAdd(subscriber, _ => Channel.CreateUnbounded<MerkezEvent>());
        var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var loop = Task.Run(
            async () =>
            {
                await foreach (var message in queue.Reader.ReadAllAsync(stop.Token))
                {
                    try
                    {
                        await handler(message, stop.Token);
                    }
                    catch (Exception) when (!stop.IsCancellationRequested)
                    {
                        queue.Writer.TryWrite(message); // not acknowledged: deliver again
                    }
                }
            },
            CancellationToken.None);
        return Task.FromResult<IAsyncDisposable>(new Subscription(stop, loop));
    }

    private sealed class Subscription(CancellationTokenSource stop, Task loop) : IAsyncDisposable
    {
        private int _disposed;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 1)
            {
                return;
            }

            await stop.CancelAsync();
            try
            {
                await loop;
            }
            catch (OperationCanceledException)
            {
                // expected on shutdown
            }

            stop.Dispose();
        }
    }
}
