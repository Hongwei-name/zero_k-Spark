# zero_k-Spark

个人使用的抖音火花维护工具。当前仓库同时提供两套实现：

1. 新的 Windows 原生客户端：`src/SparkClient/`（C# + WPF + WebView2，推荐）；
2. 原 Tampermonkey 油猴脚本：`tampermonkey/douyin-spark-helper.user.js`（保留维护）。

> 自动化操作可能违反目标平台规则并导致账号风险。仅用于个人账号的辅助操作；请遵守平台规则和当地法律。首次使用请保持 Dry Run，不要直接批量发送。

## Windows 客户端

客户端内置独立 WebView2 浏览器，支持登录抖音、刷新会话、选择目标、Dry Run、实际发送、停止任务、次数限制、随机间隔、本地配置和诊断日志。详细使用、编译和发布说明见 `src/SparkClient/README.md`。

快速运行：

```powershell
dotnet restore .\zero_k-Spark.sln
dotnet run --project .\src\SparkClient\SparkClient.csproj -c Release
```

## 安装油猴脚本

在 Tampermonkey 中新建脚本，将 `tampermonkey/douyin-spark-helper.user.js` 的内容粘贴保存；然后打开抖音网页版私信页面。脚本默认只做定位验证，不会发消息。详细说明见 `tampermonkey/README.md`。
