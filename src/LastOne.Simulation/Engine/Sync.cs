namespace LastOne.Simulation.Engine;

/// <summary>
/// The simulation calls the same async ports as the real service, backed by in-memory implementations that
/// finish at once. This helper takes the result and fails loudly if something tried to go asynchronous,
/// because that would make the run depend on the thread pool.
/// </summary>
internal static class Sync
{
    public static T Run<T>(ValueTask<T> task) =>
        task.IsCompleted ? task.GetAwaiter().GetResult() : throw NotSynchronous();

    public static T Run<T>(Task<T> task) =>
        task.IsCompleted ? task.GetAwaiter().GetResult() : throw NotSynchronous();

    private static InvalidOperationException NotSynchronous() =>
        new("A simulation port completed asynchronously.");
}
