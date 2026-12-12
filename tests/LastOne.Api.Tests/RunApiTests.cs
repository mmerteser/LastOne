using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LastOne.Api.Runs;
using LastOne.Simulation;
using LastOne.Simulation.Recording;
using LastOne.Simulation.Scenario;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace LastOne.Api.Tests;

public sealed class RunApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly JsonSerializerOptions Json = RunJson.Options;

    private static CancellationToken Timeout => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_live_run_streams_every_event_and_ends_with_the_simulation_s_metrics()
    {
        var client = factory.CreateClient();
        var events = new List<TraceEvent>();
        var finished = new TaskCompletionSource<RunFinished>();
        await using var connection = await ConnectAsync(events, finished);

        var request = new RunRequest(Level: 3, Fault: FaultKind.Duplicate, Seed: 5, Speed: 64);
        var response = await client.PostAsJsonAsync("/api/runs", request, Json, Timeout);
        var header = await response.Content.ReadFromJsonAsync<RunHeader>(Json, Timeout);
        var end = await finished.Task.WaitAsync(TimeSpan.FromSeconds(30), Timeout);

        var expected = ScenarioRunner.Run(request.ToSettings());
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(header!.RunId, end.RunId);
        Assert.False(end.Stopped);
        Assert.Equal(expected.Metrics, end.Metrics);
        Assert.Equal(expected.Events, events);

        var recording = await client.GetStringAsync($"/api/runs/{header.RunId}", Timeout);
        Assert.Equal(RunJson.Serialize(expected), recording);
    }

    [Fact]
    public async Task Only_one_run_plays_at_a_time()
    {
        await using var app = factory.WithWebHostBuilder(_ => { });
        var client = app.CreateClient();
        var slow = new RunRequest(Level: 0, Speed: 0.05);

        var first = await client.PostAsJsonAsync("/api/runs", slow, Json, Timeout);
        var second = await client.PostAsJsonAsync("/api/runs", slow, Json, Timeout);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        var current = await client.GetFromJsonAsync<CurrentRun>("/api/runs/current", Json, Timeout);
        Assert.NotNull(current);
        Assert.Null(current.Metrics);
        app.Services.GetRequiredService<LiveRunCoordinator>().Dispose();
    }

    [Theory]
    [InlineData("""{"level":5}""")]
    [InlineData("""{"level":1,"speed":1000}""")]
    [InlineData("""{"level":1,"seed":0}""")]
    [InlineData("""{"level":1,"safetyStock":9}""")]
    public async Task Bad_requests_are_refused_with_a_reason(string body)
    {
        var client = factory.CreateClient();

        var response = await client.PostAsync(
            "/api/runs",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"),
            Timeout);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Starting_runs_is_rate_limited_per_client()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Live:StartsPerMinute", "2"));
        var client = app.CreateClient();
        var invalid = new StringContent("""{"level":9}""", System.Text.Encoding.UTF8, "application/json");

        var codes = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
        {
            codes.Add((await client.PostAsync("/api/runs", invalid, Timeout)).StatusCode);
        }

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.TooManyRequests], codes);
    }

    [Fact]
    public async Task The_comparison_puts_every_layer_side_by_side()
    {
        var client = factory.CreateClient();

        var rows = (await client.GetFromJsonAsync<List<ComparisonRow>>(
            "/api/runs/compare?fault=brokerDown&seed=42", Json, Timeout))!;

        Assert.Equal([0, 1, 2, 3, 4], rows.Select(r => r.Level));
        Assert.True(rows[0].Metrics.Oversell > 0);
        Assert.Equal(0, rows[4].Metrics.Oversell);
        Assert.True(rows[2].Metrics.Cancelled > rows[3].Metrics.Cancelled);
    }

    [Fact]
    public async Task An_unknown_recording_is_not_found()
    {
        var response = await factory.CreateClient().GetAsync("/api/runs/nope", Timeout);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<HubConnection> ConnectAsync(List<TraceEvent> events, TaskCompletionSource<RunFinished> finished)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, RunsHub.Path), o =>
            {
                o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                o.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
            })
            .AddJsonProtocol(o =>
            {
                o.PayloadSerializerOptions.DefaultIgnoreCondition = Json.DefaultIgnoreCondition;
                foreach (var converter in Json.Converters)
                {
                    o.PayloadSerializerOptions.Converters.Add(converter);
                }
            })
            .Build();
        connection.On<RunBatch>(nameof(IRunsClient.Events), batch =>
        {
            lock (events)
            {
                events.AddRange(batch.Events);
            }
        });
        connection.On<RunFinished>(nameof(IRunsClient.RunFinished), f => finished.TrySetResult(f));
        await connection.StartAsync(Timeout);
        return connection;
    }
}
