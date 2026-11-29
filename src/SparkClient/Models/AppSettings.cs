namespace SparkClient.Models;

public sealed class AppSettings
{
    public int SettingsVersion { get; set; } = 2;
    public bool OnlyNeedsRenewal { get; set; } = true;
    public string Template { get; set; } = "你好，[好友昵称]，今天也顺顺利利。";
    public int MaxMessagesPerRun { get; set; } = 5;
    public int MinDelayMilliseconds { get; set; } = 1500;
    public int MaxDelayMilliseconds { get; set; } = 3500;
    public List<TargetSettings> Targets { get; set; } = [];
}
