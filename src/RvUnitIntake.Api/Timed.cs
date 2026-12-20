using System.Diagnostics;

namespace RvUnitIntake.Api;

/// <summary>A call's result, how long it took, and when it finished.</summary>
/// <param name="Result">What the call returned.</param>
/// <param name="Elapsed">How long the call took.</param>
/// <param name="FinishedAt">A <see cref="Stopwatch"/> timestamp: compare two to see which call finished first.</param>
public sealed record Timed<T>(T Result, TimeSpan Elapsed, long FinishedAt);

public static class Timed
{
    /// <summary>
    /// Runs <paramref name="call"/> and times it. Starting the call and awaiting it are
    /// separate steps: <c>var task = Timed.RunAsync(...)</c> starts it, <c>await task</c> waits.
    /// </summary>
    public static async Task<Timed<T>> RunAsync<T>(
        Func<CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var result = await call(cancellationToken);
        var finished = Stopwatch.GetTimestamp();
        return new Timed<T>(result, Stopwatch.GetElapsedTime(started, finished), finished);
    }
}
