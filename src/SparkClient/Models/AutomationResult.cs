using System.Text.Json.Serialization;

namespace SparkClient.Models;

public class AutomationResult
{
    public bool Ok { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class DiscoveryResult : AutomationResult
{
    public List<DiscoveredConversation> Conversations { get; set; } = [];
}

public sealed class SendTargetResult : AutomationResult
{
    public string? IdentityHash { get; set; }
    public string? SparkState { get; set; }
}
