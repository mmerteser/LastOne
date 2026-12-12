using LastOne.Api.Runs;
using LastOne.Application.Contracts;
using LastOne.Application.Intake;
using LastOne.Application.Outbox;
using LastOne.Application.Ports;
using LastOne.Application.Transport;
using LastOne.Infrastructure.Messaging;
using LastOne.Infrastructure.Persistence;
using LastOne.Simulation.Scenario;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LastOne.Api.Merkez;

/// <summary>
/// The real pipeline: the same intake handler and outbox relay as the simulation, on SQLite or PostgreSQL and
/// the in-memory transport or RabbitMQ.
/// </summary>
public static class MerkezSetup
{
    public const string BurstPolicy = "real-burst";

    public static IServiceCollection AddMerkez(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(MerkezOptions.Section).Get<MerkezOptions>() ?? new MerkezOptions();
        services.Configure<MerkezOptions>(configuration.GetSection(MerkezOptions.Section));
        services.AddDbContextFactory<MerkezDbContext>(db =>
        {
            if (options.Store == "postgres")
            {
                db.UseNpgsql(options.ConnectionString);
            }
            else
            {
                db.UseSqlite(options.ConnectionString);
            }
        });
        services.AddSingleton(sp => new EfMerkezStore(
            sp.GetRequiredService<IDbContextFactory<MerkezDbContext>>(),
            sp.GetRequiredService<TimeProvider>(),
            ScenarioSettings.Sku));
        services.AddSingleton<IMessageTransport>(_ => options.Transport == "rabbitmq"
            ? new RabbitMqTransport(new Uri(options.RabbitMq))
            : new InMemoryTransport());
        services.AddSingleton(sp => new OutboxRelay(
            sp.GetRequiredService<EfMerkezStore>(),
            sp.GetRequiredService<IMessageTransport>()));
        services.AddSingleton<RealBurst>();
        services.AddHostedService(sp => sp.GetRequiredService<RealBurst>());
        services.AddHostedService<OutboxRelayService>();
        return services;
    }

    public static IEndpointRouteBuilder MapMerkez(this IEndpointRouteBuilder app)
    {
        // A marketplace's webhook. Level 4: outbox and inbox on.
        app.MapPost("/merkez/orders", async (OrderMessage message, EfMerkezStore store, IMessageTransport transport, CancellationToken ct) =>
        {
            var handler = new OrderIntakeHandler(store, transport, Application.LayerSet.UpTo(4), Guid.NewGuid);
            var result = await handler.HandleAsync(message, maxAttempts: 50, ct);
            return result.Status == IntakeStatus.GaveUp
                ? Results.Problem("Too many concurrent writers; try again.", statusCode: StatusCodes.Status503ServiceUnavailable)
                : Results.Accepted();
        }).RequireRateLimiting(RunEndpoints.ReadPolicy);

        app.MapPost("/api/real/burst", async (RealBurstRequest request, RealBurst burst, CancellationToken ct) =>
        {
            if (request.Level is < 2 or > 4)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["level"] = ["level must be 2, 3 or 4"] });
            }

            return await burst.TryRunAsync(request, ct) is { } result
                ? Results.Ok(result)
                : Results.Problem("A burst is already running.", statusCode: StatusCodes.Status409Conflict);
        }).RequireRateLimiting(BurstPolicy);

        app.MapGet("/api/real", (IOptions<MerkezOptions> options) =>
            Results.Ok(new { store = options.Value.Store, transport = options.Value.Transport }));
        return app;
    }
}
