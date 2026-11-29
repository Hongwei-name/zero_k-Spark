using System.IO;
using System.Text;
using SparkClient.Models;

namespace SparkClient.Services;

public sealed class DiagnosticsService
{
    private readonly SettingsStore _store;
    public DiagnosticsService(SettingsStore store) => _store = store;

    public void Append(LogEntry entry)
    {
        Directory.CreateDirectory(_store.AppDataDirectory);
        File.AppendAllText(_store.LogPath, entry + Environment.NewLine, Encoding.UTF8);
    }

    public string BuildReport(AppSettings settings, IEnumerable<LogEntry> recentLogs)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# Spark Client Diagnostics");
        builder.AppendLine("Version: 1.0.2");
        builder.AppendLine($"Time: {ChinaClock.Now:O}");
        builder.AppendLine("Mode: One-click auto renewal");
        builder.AppendLine($"OnlyNeedsRenewal: {settings.OnlyNeedsRenewal}");
        builder.AppendLine($"KnownConversationRecords: {settings.Targets.Count}");
        builder.AppendLine($"MaxMessagesPerRun: {settings.MaxMessagesPerRun}");
        builder.AppendLine();
        builder.AppendLine("## Recent Logs");
        foreach (var log in recentLogs.TakeLast(100)) builder.AppendLine(log.ToString());
        return builder.ToString();
    }
}
