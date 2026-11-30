/**
 * 兼容内网非 HTTPS 环境的剪贴板安全写入工具。
 * 在 HTTPS / localhost 环境下优先调用 Clipboard API；
 * 在纯内网 HTTP (http://10.x.x.x:8080) 环境下自动降级到离屏 textarea + execCommand('copy')，
 * 避免 navigator.clipboard 为 undefined 时抛出异常。
 */
export async function copyTextSafe(textToCopy: string): Promise<boolean> {
  if (!textToCopy) {
    return false;
  }

  // 安全上下文优先使用现代异步剪贴板 API
  if (typeof window !== 'undefined' && window.isSecureContext && navigator.clipboard?.writeText) {
    try {
      await navigator.clipboard.writeText(textToCopy);
      return true;
    } catch {
      // 权限受限或焦点丢失时降级至 DOM 复制方案
    }
  }

  // 内网 HTTP 降级方案：创建离屏只读文本框并触发浏览器复制命令
  if (typeof document === 'undefined') {
    return false;
  }
  const hiddenTextarea = document.createElement('textarea');
  hiddenTextarea.value = textToCopy;
  hiddenTextarea.setAttribute('readonly', 'true');
  hiddenTextarea.style.position = 'fixed';
  hiddenTextarea.style.left = '-9999px';
  hiddenTextarea.style.top = '-9999px';
  hiddenTextarea.style.opacity = '0';

  document.body.appendChild(hiddenTextarea);
  try {
    hiddenTextarea.focus();
    hiddenTextarea.select();
    hiddenTextarea.setSelectionRange(0, hiddenTextarea.value.length);
    return document.execCommand('copy');
  } catch {
    return false;
  } finally {
    document.body.removeChild(hiddenTextarea);
  }
}
