using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;

namespace LastOne.Api.Runs;

public static class RunEndpoints
{
    public const string StartPolicy = "run-start";
    public const string ReadPolicy = "run-read";

    public static IEndpointRouteBuilder MapRunEndpoints(this IEndpointRouteBuilder app)
    {
        var runs = app.MapGroup("/api/runs");

        runs.MapPost("/", (RunRequest request, LiveRunCoordinator coordinator) =>
        {
            var errors = request.Validate();
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = [.. errors] });
            }

            var result = coordinator.TryStart(request);
            return result.Status == StartStatus.Busy
                ? Results.Problem("A run is already playing. Wait for it to finish.", statusCode: StatusCodes.Status409Conflict)
                : Results.Accepted($"/api/runs/{result.Header!.RunId}", result.Header);
        }).RequireRateLimiting(StartPolicy);

        runs.MapGet("/current", (LiveRunCoordinator coordinator) =>
            coordinator.Current() is { } current ? Results.Ok(current) : Results.NoContent());

        runs.MapGet("/{runId}", (string runId, LiveRunCoordinator coordinator) =>
            coordinator.Find(runId) is { } record
                ? Results.Text(RunJson.Serialize(record), "application/json")
                : Results.NotFound()).RequireRateLimiting(ReadPolicy);

        runs.MapGet("/compare", (string? fault, int? safetyStock, int? seed, ComparisonService comparison) =>
        {
            var faultKind = FaultKind.None;
            var safety = safetyStock ?? 0;
            var s = seed ?? 42;
            if ((fault is not null && (!Enum.TryParse(fault, ignoreCase: true, out faultKind) || !Enum.IsDefined(faultKind)))
                || safety is < 0 or > RunRequest.MaxSafetyStock || s is < 1 or > 1_000_000)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["request"] = ["out of range"] });
            }

            return Results.Ok(comparison.Compare(faultKind, safety, s));
        }).RequireRateLimiting(ReadPolicy);

        return app;
    }
}
