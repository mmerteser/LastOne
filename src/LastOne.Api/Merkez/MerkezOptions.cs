namespace LastOne.Api.Merkez;

/// <summary>Where the real pipeline keeps its data and sends its events.</summary>
public sealed class MerkezOptions
{
    public const string Section = "Merkez";

    /// <summary><c>sqlite</c> (light, single process) or <c>postgres</c> (full setup).</summary>
    public string Store { get; set; } = "sqlite";

    /// <summary>Defaults to a SQLite file in the temp folder, one per host instance.</summary>
    public string ConnectionString { get; set; } =
        $"Data Source={Path.Combine(Path.GetTempPath(), $"lastone-merkez-{Guid.NewGuid():N}.db")};Default Timeout=30";

    /// <summary><c>memory</c> or <c>rabbitmq</c>.</summary>
    public string Transport { get; set; } = "memory";

    public string RabbitMq { get; set; } = "amqp://guest:guest@localhost:5672/";

    public int InitialStock { get; set; } = 5;
}
