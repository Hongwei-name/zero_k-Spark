using System.Text.Json.Serialization;

namespace SparkClient.Models;

public sealed class DiscoveredConversation
{
    public string Name { get; set; } = string.Empty;
    public string SparkState { get; set; } = "unknown";
    public string IdentityHash { get; set; } = string.Empty;
    public int Occurrences { get; set; } = 1;
    public string Preview { get; set; } = string.Empty;

    [JsonIgnore]
    public bool HasDuplicateName => Occurrences > 1;

    [JsonIgnore]
    public string DisplayText => string.IsNullOrWhiteSpace(Preview) ? Name : $"{Name} — {Preview}";
}
