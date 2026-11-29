namespace SparkClient.Models;

public sealed class TargetSettings
{
    public string Name { get; set; } = string.Empty;
    public string? LastIdentityHash { get; set; }
    public string? LastSentLocalDate { get; set; }
    public DateTimeOffset? LastAttemptAt { get; set; }
    public DateTimeOffset? LastSentAt { get; set; }
    public string? LastResult { get; set; }
}
