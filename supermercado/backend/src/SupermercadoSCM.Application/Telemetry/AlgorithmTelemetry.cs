using System.Diagnostics;

namespace SupermercadoSCM.Application.Telemetry;

public sealed record TelemetryInfo(
    string Algorithm,
    string Complexity,
    long DurationUs,
    DateTime TimestampUtc,
    string Summary
);

public static class AlgorithmStopwatch
{
    public static (T Result, TelemetryInfo Telemetry) Measure<T>(
        string algorithm,
        string complexity,
        string summary,
        Func<T> action)
    {
        var startTicks = Stopwatch.GetTimestamp();
        var result = action();
        var elapsed = Stopwatch.GetElapsedTime(startTicks);

        var durationUs = Math.Max(1L, (long)Math.Round(elapsed.TotalMicroseconds));
        var telemetry = new TelemetryInfo(
            algorithm,
            complexity,
            durationUs,
            DateTime.UtcNow,
            summary
        );

        return (result, telemetry);
    }
}
