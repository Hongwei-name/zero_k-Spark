# Spark Client（Windows 原生客户端）

这是新的 C# + WPF + WebView2 独立客户端，用来替代纯 Tampermonkey 页面脚本完成抖音火花辅助。原油猴脚本仍然保留在 `tampermonkey/`，两套实现可以并存。

## 功能

- 内置 WebView2 浏览器，登录态和 Cookie 使用独立用户资料目录；
- 不在应用启动时自动操作私信，默认只打开抖音首页；
- 手动刷新会话列表；
- 手动选择或添加目标；
- Dry Run 验证目标、标题、输入框和发送控件；
- 实际发送前做目标重建、同名拦截、次数限制和随机间隔；
- 每次向页面前重新定位目标节点，避免点击虚拟列表重绘前的旧节点；
- 本地记录上次发送日期、结果、诊断日志；
- 可停止正在运行的任务；
- 可一键复制脱敏诊断信息。

## 环境

- Windows 10/11 x64；
- .NET 8 SDK（用于编译）；
- Microsoft Edge WebView2 Runtime（Windows 通常已预装）。

## 编译与运行

在项目根目录执行：

```powershell
dotnet restore .\zero_k-Spark.sln
dotnet build .\zero_k-Spark.sln -c Release
dotnet run --project .\src\SparkClient\SparkClient.csproj -c Release
```

发布客户端目录：

```powershell
dotnet publish .\src\SparkClient\SparkClient.csproj -c Release --self-contained false
```

输出目录通常为：

```text
src\SparkClient\bin\Release\net8.0-windows\publish\
```

如需生成带 `win-x64` 运行时标识的发布包，需先完成对应运行时包的 `dotnet restore -r win-x64`。

## 数据位置

配置、日志和 WebView2 登录资料位于：

```text
%LOCALAPPDATA%\ZeroKSpark\Client\
```

包括：

- `settings.json`：目标、模板、限制与本地上次发送记录；
- `automation.log`：本地运行日志；
- `webview2-profile\`：独立浏览器 Cookie 与登录会话。

删除上述目录会清空登录态和客户端配置。

## 风险控制

1. 首次使用必须保持 **Dry Run**；确认每个目标都能正确打开标题、输入框和发送控件后，再关闭 Dry Run。
2. “实际发送”仍会检查 Dry Run 开关，避免误点。
3. 默认本次上限为 5；不建议为方便而大幅提高。
4. 同名会话会直接跳过，避免只用昵称执行造成错发。
5. 目标隐藏、标题不一致、输入内容未被页面确认、发送控件不可用时都会停止或跳过。
6. 客户端无法规避抖音服务端风控；频繁使用仍可能影响账号。

## 与油猴脚本的差异

- 油猴脚本在浏览器页面上悬浮控制；客户端则通过独立 WebView2 浏览器操作。
- 油猴脚本保存在浏览器 `localStorage`；客户端保存到本机用户目录。
- 客户端不自动打开私信入口，除非手动开启选项。
- 客户端补充了停止、发送上限、随机间隔、任务日志、本地设置持久化和同名误发防护。
