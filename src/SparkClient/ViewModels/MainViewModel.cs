using System.Collections.ObjectModel;
using System.Windows;
using SparkClient.Core;
using SparkClient.Models;
using SparkClient.Services;

namespace SparkClient.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private const string CustomTemplatePresetValue = "__spark_custom_template__";

    private readonly SettingsStore _settingsStore = new();
    private readonly DiagnosticsService _diagnostics;
    private readonly AppSettings _settings;
    private WebViewAutomationService? _automation;
    private CancellationTokenSource? _runCancellation;
    private string _status = "正在初始化内置浏览器…";
    private bool _isBusy;
    private bool _browserReady;
    private bool? _isLoggedIn;
    private string? _selectedTemplatePreset;
    private long _loginCheckVersion;

    public MainViewModel()
    {
        _settings = _settingsStore.Load();
        _diagnostics = new DiagnosticsService(_settingsStore);
        Logs = [];
        TemplatePresets =
        [
            new("自定义消息 · 点击试试", CustomTemplatePresetValue),
            new("日常问候", "你好，{好友名}，今天也顺顺利利。"),
            new("续火花提醒", "{好友名}，今天也来续一下火花吧。"),
            new("轻松打招呼", "嗨，{好友名}，最近过得怎么样？")
        ];
        _selectedTemplatePreset = FindTemplatePresetValue(_settings.Template);

        AutoRenewCommand = new RelayCommand(AutoRenewAsync, () => _browserReady && !_isBusy);
        OpenDouyinCommand = new RelayCommand(OpenDouyin, () => _browserReady && !_isBusy);
        StopCommand = new RelayCommand(Stop, () => _isBusy);
        CopyDiagnosticsCommand = new RelayCommand(CopyDiagnostics);

        Log(LogLevel.Info, "配置文件：" + _settingsStore.SettingsPath);
    }

    public RelayCommand AutoRenewCommand { get; }
    public RelayCommand OpenDouyinCommand { get; }
    public RelayCommand StopCommand { get; }
    public RelayCommand CopyDiagnosticsCommand { get; }
    public ObservableCollection<LogEntry> Logs { get; }
    public IReadOnlyList<KeyValuePair<string, string>> TemplatePresets { get; }

    public string? SelectedTemplatePreset
    {
        get => _selectedTemplatePreset;
        set
        {
            value ??= CustomTemplatePresetValue;
            if (!Set(ref _selectedTemplatePreset, value)) return;
            if (value == CustomTemplatePresetValue) return;
            Template = value;
        }
    }

    public bool? IsLoggedIn => _isLoggedIn;
    public string LoginStatus => _isLoggedIn switch
    {
        true => "已登录",
        false => "未检测到登录",
        null => "正在检测登录"
    };

    public string Status { get => _status; private set => Set(ref _status, value); }

    public string Template
    {
        get => _settings.Template;
        set
        {
            if (_settings.Template == value) return;
            _settings.Template = value;
            Save();
            OnPropertyChanged();

            var selectedPreset = FindTemplatePresetValue(value);
            if (_selectedTemplatePreset == selectedPreset) return;
            _selectedTemplatePreset = selectedPreset;
            OnPropertyChanged(nameof(SelectedTemplatePreset));
        }
    }

    public bool OnlyNeedsRenewal
    {
        get => _settings.OnlyNeedsRenewal;
        set
        {
            _settings.OnlyNeedsRenewal = value;
            Save();
            OnPropertyChanged();
        }
    }

    public int MaxMessagesPerRun
    {
        get => _settings.MaxMessagesPerRun;
        set
        {
            _settings.MaxMessagesPerRun = Math.Clamp(value, 1, 50);
            Save();
            OnPropertyChanged();
        }
    }

    public int MinDelayMilliseconds
    {
        get => _settings.MinDelayMilliseconds;
        set
        {
            _settings.MinDelayMilliseconds = Math.Clamp(value, 500, 60000);
            if (_settings.MaxDelayMilliseconds < _settings.MinDelayMilliseconds)
                _settings.MaxDelayMilliseconds = _settings.MinDelayMilliseconds;
            Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(MaxDelayMilliseconds));
        }
    }

    public int MaxDelayMilliseconds
    {
        get => _settings.MaxDelayMilliseconds;
        set
        {
            _settings.MaxDelayMilliseconds = Math.Clamp(value, MinDelayMilliseconds, 120000);
            Save();
            OnPropertyChanged();
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            _isBusy = value;
            OnPropertyChanged();
            RefreshCommands();
        }
    }

    public void Attach(WebViewAutomationService automation)
    {
        _automation = automation;
        _browserReady = true;
        Status = "内置浏览器已就绪。登录抖音后即可开始。";
        Log(LogLevel.Info, "WebView2 已初始化，使用独立资料目录：" + _settingsStore.BrowserDataDirectory);
        RefreshCommands();
    }

    public async Task RefreshLoginStatusAsync()
    {
        if (_automation is null) return;

        var checkVersion = Interlocked.Increment(ref _loginCheckVersion);
        try
        {
            var isLoggedIn = await _automation.DetectLoginAsync();
            if (checkVersion != Interlocked.Read(ref _loginCheckVersion)) return;
            UpdateLoginStatus(isLoggedIn);
        }
        catch (Exception exception)
        {
            if (checkVersion != Interlocked.Read(ref _loginCheckVersion)) return;
            Log(LogLevel.Warning, "抖音登录状态检测暂不可用：" + exception.Message);
        }
    }

    private Task OpenDouyin()
    {
        _automation?.OpenDouyin();
        Status = "已打开抖音官网。请先完成登录。";
        return Task.CompletedTask;
    }

    private async Task AutoRenewAsync()
    {
        if (_automation is null) return;

        IsBusy = true;
        _runCancellation = new CancellationTokenSource();
        var cancellationToken = _runCancellation.Token;
        var attempted = 0;
        var sent = 0;

        try
        {
            if (string.IsNullOrWhiteSpace(Template))
                throw new InvalidOperationException("请先填写消息模板。");

            await RefreshLoginStatusAsync();
            if (_isLoggedIn == false)
            {
                Log(LogLevel.Warning, "未检测到抖音登录态，仍将尝试自动续火花。请在左侧浏览器完成登录。");
                Status = "未检测到登录，仍在尝试扫描会话…";
            }
            else
            {
                Status = "正在打开私信并扫描待续火花会话…";
            }
            Log(LogLevel.Info, "开始自动续火花扫描。");

            var discovery = await _automation.DiscoverAsync(openMessages: true, cancellationToken);
            if (!discovery.Ok) throw new InvalidOperationException(discovery.Message);

            var candidates = discovery.Conversations
                .Where(conversation => !OnlyNeedsRenewal || conversation.SparkState == "needs-renewal")
                .ToList();
            var today = ChinaClock.Today();
            var batch = new List<(DiscoveredConversation Conversation, TargetSettings Target)>();

            foreach (var conversation in candidates)
            {
                if (conversation.HasDuplicateName)
                {
                    Log(LogLevel.Warning, $"{conversation.Name}：存在同名会话，已跳过。");
                    continue;
                }

                var target = GetOrCreateTarget(conversation);
                if (target.LastSentLocalDate == today)
                {
                    Log(LogLevel.Info, $"{conversation.Name}：今天已处理，已跳过。");
                    continue;
                }

                batch.Add((conversation, target));
            }

            var limit = Math.Clamp(MaxMessagesPerRun, 1, 50);
            if (batch.Count > limit) batch.RemoveRange(limit, batch.Count - limit);
            if (batch.Count == 0)
            {
                Status = OnlyNeedsRenewal
                    ? "扫描完成，没有待续火花会话需要处理。"
                    : "扫描完成，没有可处理的会话。";
                Log(LogLevel.Info, Status);
                return;
            }

            Log(LogLevel.Info, $"找到 {batch.Count} 个待处理会话，单次上限为 {limit}。");
            for (var index = 0; index < batch.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var (conversation, target) = batch[index];
                attempted++;
                target.LastAttemptAt = ChinaClock.Now;
                Status = $"正在处理 {attempted}/{batch.Count} 个会话…";
                Save();

                var message = ResolveMessage(conversation.Name);
                var result = await _automation.SendTargetAsync(conversation.Name, message, cancellationToken);
                target.LastResult = result.Message;
                if (!string.IsNullOrWhiteSpace(result.IdentityHash))
                    target.LastIdentityHash = result.IdentityHash;

                if (result.Ok)
                {
                    sent++;
                    target.LastSentAt = ChinaClock.Now;
                    target.LastSentLocalDate = today;
                    Log(LogLevel.Success, $"{conversation.Name}：{result.Message}");
                }
                else
                {
                    Log(LogLevel.Error, $"{conversation.Name}：{result.Message}");
                }

                Save();
                if (index < batch.Count - 1)
                {
                    var minimumDelay = Math.Clamp(MinDelayMilliseconds, 500, 60000);
                    var maximumDelay = Math.Clamp(MaxDelayMilliseconds, minimumDelay, 120000);
                    await Task.Delay(Random.Shared.Next(minimumDelay, maximumDelay + 1), cancellationToken);
                }
            }

            Status = $"续火花完成。已发送 {sent} 条，处理 {attempted} 个会话。";
            Log(LogLevel.Info, Status);
        }
        catch (OperationCanceledException)
        {
            Status = "任务已停止。";
            Log(LogLevel.Warning, "自动续火花任务已停止。");
        }
        catch (Exception exception)
        {
            Status = exception.Message;
            Log(LogLevel.Error, "自动续火花失败：" + exception.Message);
        }
        finally
        {
            Save();
            _runCancellation?.Dispose();
            _runCancellation = null;
            IsBusy = false;
        }
    }

    private TargetSettings GetOrCreateTarget(DiscoveredConversation conversation)
    {
        var target = _settings.Targets.FirstOrDefault(item => item.Name == conversation.Name);
        if (target is not null) return target;

        target = new TargetSettings
        {
            Name = conversation.Name,
            LastIdentityHash = conversation.IdentityHash
        };
        _settings.Targets.Add(target);
        return target;
    }

    private Task Stop()
    {
        _runCancellation?.Cancel();
        Status = "正在停止…";
        return Task.CompletedTask;
    }

    private string ResolveMessage(string name)
    {
        var friendName = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
        return Template
            .Replace("{好友名}", friendName, StringComparison.Ordinal)
            .Replace("[好友昵称]", friendName, StringComparison.Ordinal)
            .Replace("[日期]", ChinaClock.Now.ToString("yyyy年M月d日"), StringComparison.Ordinal)
            .Replace("[天数]", string.Empty, StringComparison.Ordinal);
    }

    private void UpdateLoginStatus(bool? isLoggedIn)
    {
        if (_isLoggedIn == isLoggedIn) return;

        _isLoggedIn = isLoggedIn;
        OnPropertyChanged(nameof(IsLoggedIn));
        OnPropertyChanged(nameof(LoginStatus));

        if (isLoggedIn == true)
            Log(LogLevel.Success, "已检测到抖音登录态。");
        else if (isLoggedIn == false)
            Log(LogLevel.Warning, "未检测到抖音登录态，请先在左侧浏览器登录。");
    }

    private string FindTemplatePresetValue(string template)
    {
        var matchingPreset = TemplatePresets.FirstOrDefault(preset =>
            preset.Value != CustomTemplatePresetValue && preset.Value == template);
        return matchingPreset.Value ?? CustomTemplatePresetValue;
    }

    private void Save()
    {
        try { _settingsStore.Save(_settings); }
        catch (Exception exception) { Log(LogLevel.Error, "配置保存失败：" + exception.Message); }
    }

    private Task CopyDiagnostics()
    {
        try
        {
            var report = _diagnostics.BuildReport(_settings, Logs);
            Clipboard.SetText(report);
            Status = "诊断信息已复制到剪贴板。";
        }
        catch (Exception exception)
        {
            Status = "无法访问剪贴板。";
            Log(LogLevel.Warning, "复制诊断信息失败：" + exception.Message);
        }
        return Task.CompletedTask;
    }

    private void Log(LogLevel level, string message)
    {
        var entry = new LogEntry { Level = level, Message = message };
        Application.Current.Dispatcher.Invoke(() => Logs.Add(entry));
        try { _diagnostics.Append(entry); } catch { }
    }

    private void RefreshCommands()
    {
        AutoRenewCommand.RaiseCanExecuteChanged();
        OpenDouyinCommand.RaiseCanExecuteChanged();
        StopCommand.RaiseCanExecuteChanged();
    }
}
