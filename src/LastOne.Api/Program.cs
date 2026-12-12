using System.Diagnostics;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using LastOne.Api.Merkez;
using LastOne.Api.Runs;
using LastOne.Simulation.Recording;

var builder = WebApplication.CreateBuilder(args);

builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.DefaultIgnoreCondition = RunJson.Options.DefaultIgnoreCondition;
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
});
builder.Services.AddSignalR().AddJsonProtocol(o =>
{
    o.PayloadSerializerOptions.DefaultIgnoreCondition = RunJson.Options.DefaultIgnoreCondition;
    o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter(System.Text.Json.JsonNamingPolicy.CamelCase));
});
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LiveRunCoordinator>();
builder.Services.AddSingleton<ComparisonService>();
builder.Services.AddProblemDetails();
builder.Services.AddMerkez(builder.Configuration);

// A public demo gets a modest budget per client address: a run plays for many seconds anyway.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RunEndpoints.StartPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Live:StartsPerMinute", 12),
            Window = TimeSpan.FromMinutes(1),
        }));
    o.AddPolicy(RunEndpoints.ReadPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Live:ReadsPerMinute", 60),
            Window = TimeSpan.FromMinutes(1),
        }));
    o.AddPolicy(MerkezSetup.BurstPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("Live:BurstsPerMinute", 6),
            Window = TimeSpan.FromMinutes(1),
        }));
});

var app = builder.Build();

app.UseRateLimiter();
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }));
app.MapGet("/api/stats", (LiveRunCoordinator coordinator) =>
{
    using var process = Process.GetCurrentProcess();
    return Results.Ok(new
    {
        workingSetMb = Math.Round(process.WorkingSet64 / 1048576.0, 1),
        managedHeapMb = Math.Round(GC.GetTotalMemory(forceFullCollection: false) / 1048576.0, 1),
        keptRecordings = coordinator.KeptCount,
    });
});
app.MapRunEndpoints();
app.MapMerkez();
app.MapHub<RunsHub>(RunsHub.Path);
app.MapFallbackToFile("index.html");

app.Run();

/// <summary>Entry point, visible to the API tests.</summary>
public partial class Program;
