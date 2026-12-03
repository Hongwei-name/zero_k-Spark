using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using SparkClient.Models;

namespace SparkClient.Services;

public sealed class WebViewAutomationService
{
    private static readonly HashSet<string> LoginCookieNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "sessionid",
        "sessionid_ss",
        "sid_tt",
        "sid_guard",
        "uid_tt",
        "uid_tt_ss"
    };

    private readonly WebView2 _browser;
    private readonly CoreWebView2 _core;
    private int _navigationPending;
    private long _navigationVersion;

    public WebViewAutomationService(WebView2 browser)
    {
        _browser = browser;
        _core = browser.CoreWebView2;
        _core.Settings.IsWebMessageEnabled = true;
        _core.NavigationStarting += OnNavigationStarting;
        _core.NavigationCompleted += OnNavigationCompleted;
    }

    public void OpenDouyin() => _core.Navigate("https://www.douyin.com/");

    public async Task<bool?> DetectLoginAsync()
    {
        var currentUri = _browser.Source;
        if (currentUri is null || !IsDouyinHost(currentUri.Host)) return null;

        var hasLoginCookie = false;
        try
        {
            var cookies = await _core.CookieManager.GetCookiesAsync("https://www.douyin.com/");
            hasLoginCookie = cookies.Any(cookie =>
                LoginCookieNames.Contains(cookie.Name) && !string.IsNullOrWhiteSpace(cookie.Value));
        }
        catch
        {
            // DOM and URL signals remain available when CookieManager cannot be queried.
        }

        try
        {
            var response = await _core.ExecuteScriptAsync("""
(() => {
  const path = window.location.pathname.toLowerCase();
  const hasSelfProfileLink = [...document.querySelectorAll('a[href]')].some(anchor => {
    try {
      return new URL(anchor.href, window.location.href).pathname.replace(/\/+$/, '') === '/user/self';
    } catch {
      return false;
    }
  });
  const visible = node => {
    const style = window.getComputedStyle(node);
    return style.display !== 'none' && style.visibility !== 'hidden' && node.getClientRects().length > 0;
  };
  const hasLoginButton = [...document.querySelectorAll('button, a, [role="button"]')]
    .filter(visible)
    .some(node => /^(登录|登录\/注册|扫码登录)$/.test(
      (node.getAttribute('aria-label') || node.getAttribute('title') || node.innerText || node.textContent || '')
        .replace(/\s+/g, ' ').trim()
    ));
  const loginSurfaceText = [...document.querySelectorAll(
    '[role="dialog"], [data-e2e*="login"], [class*="loginModal"], [class*="login-modal"]'
  )].filter(visible).map(node => node.innerText || node.textContent || '').join(' ');
  return {
    ready: document.readyState === 'complete',
    loginPage: /(^|\/)(passport|login)(\/|$)/.test(path),
    loginPrompt: /扫码登录|手机号登录|密码登录/.test(loginSurfaceText) || hasLoginButton,
    selfProfileLink: hasSelfProfileLink
  };
})()
""");
            using var document = JsonDocument.Parse(response);
            var root = document.RootElement;
            var isLoginPage = root.TryGetProperty("loginPage", out var loginPageValue) && loginPageValue.GetBoolean();
            var hasLoginPrompt = root.TryGetProperty("loginPrompt", out var loginPromptValue) && loginPromptValue.GetBoolean();
            var hasSelfProfileLink = root.TryGetProperty("selfProfileLink", out var selfProfileValue) && selfProfileValue.GetBoolean();
            var isReady = root.TryGetProperty("ready", out var readyValue) && readyValue.GetBoolean();

            if (isLoginPage || hasLoginPrompt) return false;
            if (hasLoginCookie || hasSelfProfileLink) return true;
            return isReady ? false : null;
        }
        catch
        {
            return hasLoginCookie ? true : null;
        }
    }

    public async Task<DiscoveryResult> DiscoverAsync(bool openMessages, CancellationToken cancellationToken = default)
    {
        EnsureOnDouyin();
        var requestId = Guid.NewGuid().ToString("N");
        var script = AutomationScriptBuilder.Discover(openMessages, requestId);
        return await ExecuteAsync<DiscoveryResult>(script, requestId, cancellationToken);
    }

    public async Task<SendTargetResult> SendTargetAsync(string name, string message, CancellationToken cancellationToken)
    {
        EnsureOnDouyin();
        var requestId = Guid.NewGuid().ToString("N");
        var script = AutomationScriptBuilder.ExecuteTarget(name, message, send: true, requestId);
        return await ExecuteAsync<SendTargetResult>(script, requestId, cancellationToken);
    }

    private async Task<T> ExecuteAsync<T>(string script, string requestId, CancellationToken cancellationToken)
        where T : AutomationResult, new()
    {
        var currentStage = "pageReady";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await WaitForPageReadyAsync(cancellationToken);

            var resultCompletion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var bridgeReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var navigationStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            currentStage = "bridgeHandshake";

            void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs eventArgs)
            {
                if (!IsDouyinSource(eventArgs.Source)) return;

                try
                {
                    using var messageDocument = JsonDocument.Parse(eventArgs.WebMessageAsJson);
                    var message = messageDocument.RootElement;
                    if (message.ValueKind != JsonValueKind.Object) return;
                    if (!message.TryGetProperty("requestId", out var requestIdValue) ||
                        requestIdValue.ValueKind != JsonValueKind.String ||
                        requestIdValue.GetString() != requestId)
                    {
                        return;
                    }

                    if (message.TryGetProperty("type", out var typeValue) &&
                        typeValue.ValueKind == JsonValueKind.String)
                    {
                        var messageType = typeValue.GetString();
                        if (messageType == "bridge-ready")
                        {
                            bridgeReady.TrySetResult(true);
                            return;
                        }
                        if (messageType == "phase" &&
                            message.TryGetProperty("phase", out var phaseValue) &&
                            phaseValue.ValueKind == JsonValueKind.String)
                        {
                            currentStage = phaseValue.GetString() ?? currentStage;
                            return;
                        }
                    }

                    if (message.TryGetProperty("error", out var errorValue))
                    {
                        var errorMessage = errorValue.ValueKind == JsonValueKind.Object && errorValue.TryGetProperty("message", out var textValue)
                            ? textValue.GetString() ?? "页面脚本执行失败。"
                            : "页面脚本执行失败。";
                        resultCompletion.TrySetException(new InvalidOperationException(errorMessage));
                    }
                    else if (message.TryGetProperty("result", out var resultValue))
                    {
                        resultCompletion.TrySetResult(resultValue.GetRawText());
                    }
                }
                catch (JsonException exception)
                {
                    resultCompletion.TrySetException(new InvalidOperationException("页面返回了无效 JSON。", exception));
                }
            }

            void OnRequestNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs eventArgs) =>
                navigationStarted.TrySetResult(true);

            var navigationVersion = Interlocked.Read(ref _navigationVersion);
            _core.WebMessageReceived += OnWebMessageReceived;
            _core.NavigationStarting += OnRequestNavigationStarting;

            try
            {
                if (Interlocked.Read(ref _navigationVersion) != navigationVersion)
                    return Failure<T>("页面刚刚开始导航，请等待加载完成后重试。");

                var bridgeProbe = await _core.ExecuteScriptAsync(BuildBridgeProbe(requestId));
                if (bridgeProbe != "true")
                    return Failure<T>("WebView2 页面消息通道未启用，未执行扫描或发送。请重启客户端后重试。");

                var handshakeTimeout = Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
                var handshake = await Task.WhenAny(bridgeReady.Task, navigationStarted.Task, handshakeTimeout);
                if (bridgeReady.Task.IsCompleted)
                {
                    await bridgeReady.Task;
                }
                else
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (navigationStarted.Task.IsCompleted)
                        return Failure<T>("WebView2 消息通道探测期间页面发生导航，未执行扫描或发送。");
                    if (handshake == handshakeTimeout)
                        return Failure<T>("WebView2 页面消息事件未到达 C#，未执行扫描或发送。");
                }

                currentStage = "scriptStart";
                await _core.ExecuteScriptAsync(BuildResultBridge(script, requestId));

                var timeout = Task.Delay(TimeSpan.FromSeconds(20), cancellationToken);
                var completed = await Task.WhenAny(resultCompletion.Task, navigationStarted.Task, timeout);
                if (resultCompletion.Task.IsCompleted)
                {
                    var json = await resultCompletion.Task;
                    var result = JsonSerializer.Deserialize<T>(json, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    return result ?? Failure<T>("页面返回格式无法解析：" + Truncate(json));
                }

                cancellationToken.ThrowIfCancellationRequested();
                if (navigationStarted.Task.IsCompleted)
                    return Failure<T>($"阶段 [{currentStage}]: 脚本执行期间页面发生导航。请重新尝试。");
                if (completed == timeout)
                {
                    await SignalPageCancellationAsync(requestId);
                    return Failure<T>($"阶段 [{currentStage}]: 等待页面脚本返回结果超时。请刷新左侧页面后重试。");
                }

                return Failure<T>($"阶段 [{currentStage}]: 页面脚本未返回结果。");
            }
            finally
            {
                _core.WebMessageReceived -= OnWebMessageReceived;
                _core.NavigationStarting -= OnRequestNavigationStarting;
            }
        }
        catch (OperationCanceledException)
        {
            await SignalPageCancellationAsync(requestId);
            throw;
        }
        catch (Exception exception)
        {
            return Failure<T>($"阶段 [{currentStage}]: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static string BuildResultBridge(string script, string requestId)
    {
        var requestIdJson = JsonSerializer.Serialize(requestId);
        return $$"""
(async () => {
  const requestId = {{requestIdJson}};
  const sendResult = result => window.chrome.webview.postMessage({ requestId, type: 'result', result });
  const sendError = error => window.chrome.webview.postMessage({
    requestId,
    type: 'result',
    error: { message: error && error.message ? error.message : String(error) }
  });
  try {
    const res = await ({{script}});
    sendResult(res);
  } catch (err) {
    sendError(err);
  }
})();
true
""";
    }

    private static string BuildBridgeProbe(string requestId) => $$"""
(function () {
  if (!window.chrome || !window.chrome.webview || typeof window.chrome.webview.postMessage !== 'function') return false;
  window.chrome.webview.postMessage({ requestId: {{JsonSerializer.Serialize(requestId)}}, type: 'bridge-ready' });
  return true;
})()
""";

    private static string Truncate(string value) =>
        value.Length <= 500 ? value : value[..500] + "…";

    private Task SignalPageCancellationAsync(string requestId)
    {
        try
        {
            _core.PostWebMessageAsJson(JsonSerializer.Serialize(new { requestId, type = "cancel" }));
        }
        catch
        {
            // The page may have navigated or the WebView may already be closing.
        }

        return Task.CompletedTask;
    }

    private void EnsureOnDouyin()
    {
        var host = _browser.Source?.Host;
        if (!string.Equals(host, "www.douyin.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请先在左侧浏览器中打开抖音并登录。");
    }

    private async Task WaitForPageReadyAsync(CancellationToken cancellationToken)
    {
        const int timeoutMilliseconds = 30000;
        var started = Environment.TickCount64;
        while (Environment.TickCount64 - started < timeoutMilliseconds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Volatile.Read(ref _navigationPending) == 0)
            {
                string stateJson;
                try
                {
                    stateJson = await _core.ExecuteScriptAsync(
                        "({ href: window.location.href, readyState: document.readyState })");
                }
                catch (InvalidOperationException)
                {
                    await Task.Delay(100, cancellationToken);
                    continue;
                }
                catch (System.Runtime.InteropServices.COMException)
                {
                    await Task.Delay(100, cancellationToken);
                    continue;
                }

                using var stateDocument = JsonDocument.Parse(stateJson);
                var state = stateDocument.RootElement;
                if (state.ValueKind == JsonValueKind.Object &&
                    state.TryGetProperty("href", out var hrefValue) &&
                    state.TryGetProperty("readyState", out var readyStateValue) &&
                    hrefValue.ValueKind == JsonValueKind.String &&
                    readyStateValue.ValueKind == JsonValueKind.String &&
                    Uri.TryCreate(hrefValue.GetString(), UriKind.Absolute, out var pageUri) &&
                    string.Equals(pageUri.Host, "www.douyin.com", StringComparison.OrdinalIgnoreCase) &&
                    string.Equals(readyStateValue.GetString(), "complete", StringComparison.Ordinal) &&
                    Volatile.Read(ref _navigationPending) == 0)
                {
                    return;
                }
            }

            await Task.Delay(100, cancellationToken);
        }

        throw new TimeoutException("等待抖音页面导航完成超时。");
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs eventArgs)
    {
        Interlocked.Increment(ref _navigationVersion);
        Volatile.Write(ref _navigationPending, 1);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs eventArgs) =>
        Volatile.Write(ref _navigationPending, 0);

    private static bool IsDouyinSource(string? source) =>
        Uri.TryCreate(source, UriKind.Absolute, out var uri) &&
        string.Equals(uri.Host, "www.douyin.com", StringComparison.OrdinalIgnoreCase);

    private static bool IsDouyinHost(string host) =>
        string.Equals(host, "douyin.com", StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith(".douyin.com", StringComparison.OrdinalIgnoreCase);

    private static T Failure<T>(string message) where T : AutomationResult, new() => new() { Ok = false, Message = message };
}
