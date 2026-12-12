using LastOne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LastOne.IntegrationTests;

/// <summary>
/// Where the real services are. Locally they come from apt-installed PostgreSQL and RabbitMQ, in CI from
/// service containers; both set LASTONE_PG and LASTONE_RABBITMQ. Without them the PostgreSQL and RabbitMQ
/// tests are skipped, unless LASTONE_REQUIRE_INFRA=1 (CI), where a missing service is a failure.
/// </summary>
internal static class Infra
{
    public const string Sku = "LO-CEZVE-01";

    public static string? Postgres => Environment.GetEnvironmentVariable("LASTONE_PG");

    public static Uri? RabbitMq =>
        Environment.GetEnvironmentVariable("LASTONE_RABBITMQ") is { Length: > 0 } uri ? new Uri(uri) : null;

    private static bool Required => Environment.GetEnvironmentVariable("LASTONE_REQUIRE_INFRA") == "1";

    public static void Need(object? setting, string name)
    {
        if (setting is null)
        {
            Assert.False(Required, $"{name} is required (LASTONE_REQUIRE_INFRA=1) but not configured.");
            Assert.Skip($"{name} is not configured.");
        }
    }

    /// <summary>A fresh, empty Merkez database with <paramref name="onHand"/> units.</summary>
    public static async Task<(EfMerkezStore Store, IDbContextFactory<MerkezDbContext> Contexts)> FreshStoreAsync(
        string provider,
        int onHand)
    {
        var options = new DbContextOptionsBuilder<MerkezDbContext>();
        if (provider == "postgres")
        {
            Need(Postgres, "LASTONE_PG");
            var name = $"lastone_test_{Guid.NewGuid():N}";
            await using (var admin = new NpgsqlConnection(Postgres))
            {
                await admin.OpenAsync();
                await using var create = new NpgsqlCommand($"CREATE DATABASE {name}", admin);
                await create.ExecuteNonQueryAsync();
            }

            options.UseNpgsql(new NpgsqlConnectionStringBuilder(Postgres) { Database = name, MaxPoolSize = 30 }.ConnectionString);
        }
        else
        {
            var file = Path.Combine(Path.GetTempPath(), $"lastone-{Guid.NewGuid():N}.db");
            options.UseSqlite($"Data Source={file};Default Timeout=30");
        }

        var contexts = new Factory(options.Options);
        var store = new EfMerkezStore(contexts, TimeProvider.System, Sku);
        await store.ResetAsync(onHand, CancellationToken.None);
        return (store, contexts);
    }

    private sealed class Factory(DbContextOptions<MerkezDbContext> options) : IDbContextFactory<MerkezDbContext>
    {
        public MerkezDbContext CreateDbContext() => new(options);
    }
}
