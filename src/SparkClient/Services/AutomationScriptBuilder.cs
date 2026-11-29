using System.Text.Json;

namespace SparkClient.Services;

public static class AutomationScriptBuilder
{
    public static string Discover(bool openMessages, string requestId) => $$"""
(async function () {
  const openMessages = {{(openMessages ? "true" : "false")}};
  const requestId = {{JsonSerializer.Serialize(requestId)}};
  let cancelled = false;
  const onHostMessage = event => {
    if (event.data?.requestId === requestId && event.data?.type === 'cancel') cancelled = true;
  };
  window.chrome.webview.addEventListener('message', onHostMessage);
  function isCancelled() { return cancelled; }
  function reportPhase(phase) {
    window.chrome.webview.postMessage({ requestId, type: 'phase', phase });
  }
  {{CommonRuntime()}}
  try {
    if (openMessages) {
      reportPhase('ensureMessagesOpen');
      if (!await ensureMessagesOpen())
        return { ok: false, conversations: [], message: '阶段 [ensureMessagesOpen]: 未找到消息入口或私信面板未展开' };
    }
    reportPhase('conversationRows');
    const rows = conversationRows();
    if (!rows.length)
      return { ok: false, conversations: [], message: '阶段 [conversationRows]: 私信面板内未找到会话项' };
    const found = rows.map(row => ({
      name: conversationName(row),
      sparkState: sparkState(row),
      identityHash: identityHash(row),
      preview: previewText(row)
    })).filter(item => item.name);
    const grouped = new Map();
    for (const item of found) {
      const existing = grouped.get(item.name);
      if (existing) existing.occurrences += 1;
      else grouped.set(item.name, { ...item, occurrences: 1 });
    }
    const conversations = [...grouped.values()].sort((a, b) => a.name.localeCompare(b.name, 'zh-Hans-CN'));
    return { ok: true, conversations, message: `已发现 ${conversations.length} 个会话。` };
  } catch (error) {
    return { ok: false, message: error && error.message ? error.message : String(error) };
  } finally {
    window.chrome.webview.removeEventListener('message', onHostMessage);
  }
})()
""";

    public static string ExecuteTarget(string name, string message, bool send, string requestId)
    {
        var nameJson = JsonSerializer.Serialize(name);
        var messageJson = JsonSerializer.Serialize(message);
        var requestIdJson = JsonSerializer.Serialize(requestId);
        var sendJson = send ? "true" : "false";
        return $$"""
(async function () {
  const targetName = {{nameJson}};
  const targetMessage = {{messageJson}};
  const shouldSend = {{sendJson}};
  const requestId = {{requestIdJson}};
  let cancelled = false;
  const onHostMessage = event => {
    if (event.data?.requestId === requestId && event.data?.type === 'cancel') cancelled = true;
  };
  window.chrome.webview.addEventListener('message', onHostMessage);
  function reportPhase(phase) {
    window.chrome.webview.postMessage({ requestId, type: 'phase', phase });
  }
  function isCancelled() { return cancelled; }
  function throwIfCancelled() {
    if (isCancelled()) throw new Error('操作已取消。');
  }
  {{CommonRuntime()}}
  try {
    reportPhase('ensureMessagesOpen');
    if (!await ensureMessagesOpen())
      return { ok: false, message: '阶段 [ensureMessagesOpen]: 未找到消息入口或私信面板未展开' };
    throwIfCancelled();
    reportPhase('conversationRows');
    let targetRow = await waitFor(
      () => conversationRows().find(row => conversationName(row) === targetName),
      3000
    );
    if (!targetRow && await reopenMessagesPanel()) {
      reportPhase('conversationRows');
      targetRow = await waitFor(
        () => conversationRows().find(row => conversationName(row) === targetName),
        3000
      );
    }
    if (!targetRow)
      return { ok: false, message: '阶段 [conversationRows]: 私信面板内未找到会话项' };

    // 每次操作都重新定位节点，避免虚拟列表重绘后点击旧 DOM 节点。
    const rows = conversationRows().filter(row => conversationName(row) === targetName);
    if (!rows.length) return { ok: false, message: '未找到目标会话，或会话未在当前可见列表中加载。' };
    if (rows.length > 1) return { ok: false, message: `检测到 ${rows.length} 个同名会话，为避免错发已停止。` };
    const row = rows[0];
    const targetIdentityHash = identityHash(row);
    const spark = sparkState(row);
    throwIfCancelled();
    reportPhase('openTarget');
    clickElement(row);

    const titleReady = await waitFor(() => visibleTitle().includes(targetName), 5000);
    throwIfCancelled();
    if (!titleReady) return { ok: false, message: '打开后的会话标题未确认一致，已停止以防止错发。', identityHash: targetIdentityHash, sparkState: spark };

    const input = await waitFor(findInput, 5000);
    throwIfCancelled();
    if (!input) return { ok: false, message: '未找到可编辑的消息输入框。', identityHash: targetIdentityHash, sparkState: spark };
    const sendControl = await waitFor(findSendControl, 5000);
    throwIfCancelled();
    if (!sendControl) return { ok: false, message: '未找到发送控件。', identityHash: targetIdentityHash, sparkState: spark };
    if (isDisabled(sendControl)) return { ok: false, message: '发送控件当前不可用。', identityHash: targetIdentityHash, sparkState: spark };

    if (!shouldSend) {
      return { ok: true, message: 'Dry Run 验证通过：目标、标题、输入框和发送控件均已确认。', identityHash: targetIdentityHash, sparkState: spark };
    }

    throwIfCancelled();
    reportPhase('sendMessage');
    input.focus();
    if (input.matches('textarea, input')) {
      const descriptor = Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype, 'value') || Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
      descriptor?.set?.call(input, targetMessage);
      input.dispatchEvent(new Event('input', { bubbles: true }));
    } else {
      const range = document.createRange();
      range.selectNodeContents(input);
      const selection = window.getSelection();
      selection.removeAllRanges();
      selection.addRange(range);
      document.execCommand?.('delete', false);
      if (!document.execCommand?.('insertText', false, targetMessage)) {
        return { ok: false, message: '浏览器拒绝写入编辑器，已取消发送。', identityHash: targetIdentityHash, sparkState: spark };
      }
    }

    const normalized = normalize(targetMessage);
    const written = await waitFor(() => normalize(input.value || input.textContent || '') === normalized, 2000);
    throwIfCancelled();
    if (!written) return { ok: false, message: '输入内容未被页面编辑器确认，已取消发送。', identityHash: targetIdentityHash, sparkState: spark };

    const activeSendControl = await waitFor(findSendControl, 1500);
    throwIfCancelled();
    if (!activeSendControl || isDisabled(activeSendControl)) return { ok: false, message: '消息已写入，但发送控件不可用。', identityHash: targetIdentityHash, sparkState: spark };
    throwIfCancelled();
    clickElement(activeSendControl);
    const sent = await waitFor(() => normalize(input.value || input.textContent || '') === '', 5000);
    throwIfCancelled();
    if (!sent) return { ok: false, message: '发送后输入框未清空，发送状态无法确认。', identityHash: targetIdentityHash, sparkState: spark };
    return { ok: true, message: '发送完成。', identityHash: targetIdentityHash, sparkState: spark };
  } catch (error) {
    return { ok: false, message: error && error.message ? error.message : String(error) };
  } finally {
    window.chrome.webview.removeEventListener('message', onHostMessage);
  }
})()
""";
    }

    private static string CommonRuntime() => """
function visible(node) {
  if (!node) return false;
  const style = window.getComputedStyle(node);
  return style.display !== 'none' && style.visibility !== 'hidden' && node.getClientRects().length > 0;
}
function textLines(node) {
  return String(node?.innerText || node?.textContent || '').split('\n').map(s => s.replace(/\s+/g, ' ').trim()).filter(Boolean);
}
function normalize(value) { return String(value).replace(/[\s\u200B]+/g, ' ').trim(); }
function sleep(ms) { return new Promise(resolve => setTimeout(resolve, ms)); }
const operationDeadline = Date.now() + 40000;
async function waitFor(check, timeout = 8000) {
  const started = Date.now();
  const deadline = Math.min(started + timeout, operationDeadline);
  while (Date.now() < deadline) {
    if (typeof isCancelled === 'function' && isCancelled()) return null;
    const result = check();
    if (result) return result;
    await sleep(150);
  }
  return null;
}
function messageDialog() {
  const dialog = [...document.querySelectorAll('[data-e2e="im-dialog"]')].find(visible) || null;
  return dialog;
}
function inDialog(node) { const dialog = messageDialog(); return dialog && dialog.contains(node); }
function conversationRows() {
  const dialog = messageDialog();
  if (!dialog) return [];
  const rows = [...dialog.querySelectorAll('[data-e2e="conversation-item"]')].filter(visible);
  if (rows.length) return rows;
  return [...dialog.querySelectorAll('[class*="conversationConversationItemwrapper"]')].filter(visible);
}
function conversationName(row) {
  const title = row.querySelector('[class*="conversationConversationItemtitleWrapper"], [data-e2e*="conversation-title"], [class*="title"]');
  const lines = textLines(title || row);
  return lines.find(line => line.length <= 48 && !/^(消息|搜索|置顶|已读|未读|刚刚|昨天|\d{1,2}:\d{2})$/.test(line)) || '';
}
function previewText(row) {
  const name = conversationName(row);
  return textLines(row).filter(line => line !== name).slice(-2).join(' / ');
}
function identityHash(row) {
  const src = [...row.querySelectorAll('img')].map(img => img.currentSrc || img.src || '').join('|');
  let hash = 5381;
  for (let i = 0; i < src.length; i++) hash = ((hash << 5) + hash + src.charCodeAt(i)) >>> 0;
  return hash.toString(16);
}
function sparkState(row) {
  const streak = row.querySelector('[class*="commonStreakstreakContainer"]');
  const hint = row.querySelector('[class*="ConversationItemHinttextBox"]');
  if (/\[?续火花\]?|待续火花/.test(normalize(hint?.textContent || ''))) return 'needs-renewal';

  const markers = streak
    ? [...streak.querySelectorAll('img, svg, [class*="icon"]')]
    : [...row.querySelectorAll('img')];
  const markerText = markers.map(node => {
    const style = window.getComputedStyle(node);
    return [
      node.currentSrc,
      node.getAttribute('src'),
      node.getAttribute('data-src'),
      node.getAttribute('class'),
      style.backgroundImage
    ].filter(Boolean).join(' ');
  }).join(' ');
  if (/(?:streak_)?gray|gray_(?:normal|bosom|couple|family|mate|soulmate)|to_recover/i.test(markerText))
    return 'needs-renewal';
  if (/(?:flame_icon|notice_flame_icon|chat_days|streak)/i.test(markerText)) return 'active';
  return 'unknown';
}
function clickElement(node) {
  const target = node.closest('button, [role="button"], .messageMsgInputpublishBtn, [data-e2e*="send"]') || node;
  if (window.PointerEvent) target.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, cancelable: true, pointerId: 1, pointerType: 'mouse', isPrimary: true }));
  target.dispatchEvent(new MouseEvent('mousedown', { bubbles: true, cancelable: true, view: window }));
  if (window.PointerEvent) target.dispatchEvent(new PointerEvent('pointerup', { bubbles: true, cancelable: true, pointerId: 1, pointerType: 'mouse', isPrimary: true }));
  target.dispatchEvent(new MouseEvent('mouseup', { bubbles: true, cancelable: true, view: window }));
  if (target instanceof HTMLElement) target.click();
  else target.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true, view: window }));
}
function visibleTitle() {
  const dialog = messageDialog() || document;
  const candidates = [...dialog.querySelectorAll('.StackLayoutStackChatHeadertitle, [data-e2e*="conversation-title"], [data-e2e*="chat-title"], h1, h2')].filter(visible);
  return candidates.map(node => textLines(node).join(' ')).join(' | ');
}
function messageEntry() {
  const selectors = [
    '[data-e2e="im-entry"] [data-e2e="something-button"]',
    '[data-e2e="something-button"]',
    'button',
    '[role="button"]',
    'a',
    '[data-e2e="im-entry"]'
  ];
  for (const selector of selectors) {
    const candidates = [...document.querySelectorAll(selector)].filter(visible);
    for (const node of candidates) {
      const labels = [node.getAttribute('aria-label'), node.getAttribute('title')]
        .filter(Boolean)
        .map(label => normalize(label));
      if (labels.includes('消息') || textLines(node).some(line => normalize(line) === '消息')) return node;
    }
  }
  return null;
}
function messageSurfaceReady() {
  const dialog = messageDialog();
  return Boolean(dialog && conversationRows().length);
}
async function ensureMessagesOpen() {
  if (messageSurfaceReady()) return true;
  if (messageDialog()) {
    if (await waitFor(messageSurfaceReady, 5000)) return true;
    return await reopenMessagesPanel();
  }
  const entry = await waitFor(messageEntry, 4000);
  if (!entry) return false;
  clickElement(entry);
  return Boolean(await waitFor(messageSurfaceReady, 5000));
}
async function reopenMessagesPanel() {
  const entry = await waitFor(messageEntry, 4000);
  if (!entry) return false;
  clickElement(entry);
  if (!await waitFor(() => !messageDialog(), 2000)) return false;

  const reopenedEntry = await waitFor(messageEntry, 4000);
  if (!reopenedEntry) return false;
  clickElement(reopenedEntry);
  return Boolean(await waitFor(messageSurfaceReady, 5000));
}
function findInput() {
  const dialog = messageDialog() || document;
  const selectors = [
    '[data-e2e="msg-input"] [contenteditable="true"]',
    '[data-e2e="msg-input"] textarea',
    '[contenteditable="true"]',
    'textarea'
  ];
  for (const selector of selectors) {
    const input = [...dialog.querySelectorAll(selector)].find(visible);
    if (input) return input;
  }
  return null;
}
function findSendControl() {
  const dialog = messageDialog() || document;
  const selectors = [
    '[data-e2e="send-msg-btn"]',
    'svg.messageMsgInputpublishBtn.e2e-send-msg-btn',
    'svg.messageMsgInputpublishBtn',
    '[data-e2e="msg-input"] [data-e2e*="send"]',
    '[data-e2e="msg-input"] *[class*="send"]',
    '[data-e2e="msg-input"] *[class*="publishBtn"]'
  ];
  return selectors.flatMap(selector => [...dialog.querySelectorAll(selector)]).filter(visible)[0] || null;
}
function isDisabled(node) {
  return node.matches('[disabled], [aria-disabled="true"]') || !!node.closest('[disabled], [aria-disabled="true"]');
}
""";
}
