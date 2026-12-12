using Microsoft.AspNetCore.SignalR;

namespace LastOne.Api.Runs;

/// <summary>
/// The live stream. Runs are started over HTTP (so they can be rate limited); the hub only pushes. A client
/// that connects in the middle of a run asks for what it missed with <see cref="Current"/>.
/// </summary>
public sealed class RunsHub(LiveRunCoordinator coordinator) : Hub<IRunsClient>
{
    public const string Path = "/hubs/runs";

    public CurrentRun? Current() => coordinator.Current();
}
