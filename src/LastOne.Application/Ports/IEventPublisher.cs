using LastOne.Application.Contracts;

namespace LastOne.Application.Ports;

/// <summary>The publishing half of the message transport.</summary>
public interface IEventPublisher
{
    /// <exception cref="TransportUnavailableException">The broker did not accept the message.</exception>
    ValueTask PublishAsync(MerkezEvent message, CancellationToken cancellationToken);
}

/// <summary>
/// A message transport: the in-memory one for a single process, RabbitMQ for the full setup. Delivery is at
/// least once, so handlers must tolerate repeats.
/// </summary>
public interface IMessageTransport : IEventPublisher
{
    /// <summary>
    /// Starts delivering events for <paramref name="subscriber"/>: its own verdicts and every broadcast.
    /// A handler that throws leaves the message unacknowledged, so it is delivered again.
    /// </summary>
    Task<IAsyncDisposable> SubscribeAsync(
        string subscriber,
        Func<MerkezEvent, CancellationToken, Task> handler,
        CancellationToken cancellationToken);
}

public sealed class TransportUnavailableException(string message, Exception? inner = null) : Exception(message, inner);
