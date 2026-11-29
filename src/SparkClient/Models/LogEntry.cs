namespace SparkClient.Models;

public enum LogLevel { Info, Success, Warning, Error }

public sealed class LogEntry
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public LogLevel Level { get; init; }
    public string Message { get; init; } = string.Empty;
    public override string ToString() => $"{Timestamp:HH:mm:ss} [{Level}] {Message}";
}
