using LastOne.Application.Contracts;
using LastOne.Application.Ports;

namespace LastOne.Tests.Application;

/// <summary>A publisher that can be switched off, standing in for a broker that is down.</summary>
internal sealed class SwitchablePublisher : IEventPublisher
{
    public bool IsDown { get; set; }

    public List<MerkezEvent> Published { get; } = [];

    public ValueTask PublishAsync(MerkezEvent message, CancellationToken cancellationToken)
    {
        if (IsDown)
        {
            throw new TransportUnavailableException("down");
        }

        Published.Add(message);
        return ValueTask.CompletedTask;
    }
}
