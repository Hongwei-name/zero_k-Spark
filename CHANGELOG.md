# Changelog

## Spark Client v2.0.0 - 2026-12-03

- **设置一屏看全。** 窗口换成浅色布局，常用操作放在顶部，左边继续浏览抖音，右边集中摆放处理范围、消息模板和运行日志。设置区一屏能看全，长模板和日志可以在各自的框里滚动。
- **登录状态自动更新。** 打开客户端或在内置浏览器里登录后，右上角会显示登录状态。检测到已登录时，左上角的「打开抖音/登录」会收起来，检测不到时会重新显示。底部状态栏会告诉你浏览器是否就绪、任务正在做什么。登录检测偶尔没认出来时，仍然可以点「一键自动续火花」，日志会提醒你检查登录。
- **常用消息点一下就能用。** 下拉框里有「日常问候」「续火花提醒」和「轻松打招呼」。想自己写时，下拉框会显示「自定义消息 · 点击试试」。选好的模板还可以继续改，编辑后会自动保存。
- **发送时自动填昵称。** 点编辑框旁边的 `{好友名}` 就能插入这个占位符，发送时会替换成当前会话的昵称。旧模板里的 `[好友昵称]` 和 `[日期]` 照常可用。
- **查日志更方便。** 遇到长路径可以横向滚动查看。点「复制诊断信息」后，底部会提示已复制，可以直接粘贴到反馈里。

**下载与升级**

下载 Windows x64 版 `SparkClient.exe`，双击就能用。客户端免安装，运行需要 Microsoft Edge WebView2 Runtime。从旧版升级时，退出旧程序后替换 EXE 即可。原来的设置、消息模板和内置浏览器的登录资料会继续沿用。

## Spark Client 1.0.1 - 2026-09-05

- Fix blank scan failures caused by returning an unresolved JavaScript Promise from WebView2 `ExecuteScriptAsync`; asynchronous page results are now stored in a page slot and polled synchronously.
- Include the page result or exception type and message in diagnostics when automation returns an unrecognized response.

## Spark Client 1.0.0 - 2026-09-04

- Added a standalone Windows client based on C#, WPF, and WebView2 while preserving the Tampermonkey script.
- Added independent WebView2 login state, settings persistence, diagnostics logging, manual target management, Dry Run, actual sending, stop control, per-run limits, randomized delays, duplicate-name protection, and title/input/send-control validation.
- The client no longer opens the message drawer automatically unless the user explicitly enables that option.

## 1.0.17 - 2026-09-04

- Automatically open the Douyin message drawer and conversation list during panel initialization so users do not need to open Messages manually before conversation discovery.
- Queue an execution click made during initialization until the loading sequence finishes.

## 1.0.16 - 2026-09-04

- Show “正在加载配置…” while the panel waits for Douyin navigation and message data to mount, instead of displaying an intermediate “未识别到会话” state.

## 1.0.15 - 2026-09-04

- Wait for the Douyin message entry and conversation rows to mount on a cold first page load before reporting a missing list or friend.
- Clarify startup failure messages so they distinguish delayed loading from an invalid login state.

## 1.0.14 - 2026-09-04

- Fix conversation-list recovery when the message drawer opens directly into a chat detail view.
- Redesign the panel with a light iOS-style interface and add a close control.

## 1.0.13 - 2026-09-04

- Remove the desktop client, API, Playwright automation, packaging, test, deployment, and local runtime code. The repository now contains only the Tampermonkey script and its documentation.
- Wait for the opened message drawer to finish rendering selected conversation rows before the same execution proceeds, removing the need to click “立即执行” twice.
- Disable repeated runs while an execution is active.
- Detect a pending spark renewal from the conversation-row flame asset (`gray`, `streak_gray`, or `to_recover`) and label it as “待续火花” in the target list.

## 1.0.12 - 2026-09-03

- Fix message-list opening against the saved live homepage DOM: click the actionable `something-button` nested inside `im-entry`, rather than its non-interactive wrapper.

## 1.0.11 - 2026-09-03

- Resolve the verified top-nav “消息” control from its `p.phl13lpd` label as a fallback when CSS-module classes change.
- Retry the opening click on the entry wrapper for layouts that bind the message-list handler to the parent container.

## 1.0.10 - 2026-09-03

- Restore the native click path for the verified HTML “消息” entry so it opens the message list; retain the SVG-specific event dispatch only for the send icon.
- Treat an appeared conversation row as confirmation that the message list opened, including layouts without the legacy drawer wrapper.

## 1.0.9 - 2026-09-03

- Fix real send-button activation: Douyin's send control is an SVG, so dispatch a bubbling mouse click instead of calling the unavailable SVG `.click()` method.
- Report unexpected execution exceptions in the panel instead of leaving the status stuck at “正在点击发送”.

## 1.0.8 - 2026-09-03

- Match the verified Douyin message entry (`data-e2e="something-button"`) by its visible “消息” label instead of relying only on the outdated `im-entry` identifier.
- Match the verified red send SVG (`messageMsgInputpublishBtn`, `e2e-send-msg-btn`) directly, including layouts where it is outside the `im-dialog` wrapper.

## 1.0.7 - 2026-09-03

- Automatically open the Douyin message drawer and, when necessary, return from an open chat to the conversation list before locating targets.
- Require the visible chat header to match the selected recipient before any message action; an input box alone no longer passes verification.
- Use the browser's native editable-content path only, preventing text that appears in the editor but is treated as an empty message by Douyin.
- Send through the interactive send-control container and show each open, write, readiness, and send stage in the panel status.

## 1.0.6 - 2026-09-03

- Restrict friend discovery to actual conversation rows inside the Douyin message drawer.
- Exclude page navigation, download cards, and footer content from the friend list.
- Cancel a send when the message text cannot be confirmed in the editor, preventing blank-message clicks.
- Clarify the Dry Run switch and its successful verification status.

## 1.0.5 - 2026-09-03

- Send messages through the verified SVG send control using native pointer and mouse events.
- Use the browser's native text insertion path for the Slate message editor and normalize its zero-width placeholder before confirming send success.

## 1.0.4 - 2026-09-03

- Adapted the conversation row, chat title, message editor, and send-control selectors to the verified Douyin web message drawer.
- Dry Run now verifies the conversation, message editor, and send control without entering text or clicking send.

## 1.0.3 - 2026-09-03

- Open target conversations with simulated pointer interaction before each task.
- Verify that the chat is open from the visible chat title or message input, without requiring a selected-state marker on the conversation row.

## 1.0.2 - 2026-09-03

- Fixed checkbox sizing in the control panel.
- Confirm the selected conversation using either its active state or the visible chat title, instead of assuming a heading tag.
- Added `scripts/Release.ps1` to increment the Tampermonkey version consistently for future releases.

## 1.0.1 - 2026-09-03

- Fixed conversation discovery for current Douyin web message-list variants.
- Added a manual nickname or remark-name fallback when automatic discovery is unavailable.
- Added persistent drag-and-drop positioning for the control panel.
- Constrained the panel to the viewport so controls are not cut off on smaller windows.
- Tightened conversation-title validation and only record a message after the input is cleared.

## 1.0.0 - 2026-09-03

- Initial project structure and local Tampermonkey helper.
