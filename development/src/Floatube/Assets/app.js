'use strict';
const $ = id => document.getElementById(id);
const host = message => window.chrome.webview.postMessage(message);
let player = null, pending = null, apiReady = false, playerReady = false, loadingTimer = null, selectedId = '';
const diagnostic = value => host({ type: 'diagnostic', value });
function notice(text, error = false) {
  $('status').textContent = text;
  $('status').title = text;
  $('status').classList.toggle('error', error);
  $('status-dot').classList.toggle('error', error);
}
const errors = {
  2: '影片網址無效，請重新貼上。',
  5: '影片無法在此播放器播放，請在 YouTube 開啟。',
  100: '找不到影片，可能已刪除或設為私人。',
  101: '這部影片不允許嵌入播放，請在 YouTube 開啟。',
  150: '這部影片不允許嵌入播放，請在 YouTube 開啟。',
  153: 'YouTube 拒絕播放器來源識別，請在 YouTube 開啟。'
};
function loadVideo(video) {
  $('cc-overlay').hidden = true;
  $('cc-overlay').textContent = '';
  pending = video;
  selectedId = video.id;
  $('external').disabled = false;
  notice('正在連線 YouTube…');
  clearTimeout(loadingTimer);
  loadingTimer = setTimeout(() => notice('連線較久；請確認網路，或按「在 YouTube 開啟」。', true), 20000);
  if (!apiReady) { ensureApi(); return; }
  $('empty').hidden = true;
  $('empty').style.display = 'none';
  $('player-wrap').hidden = false;
  // Give the native surface a frame to show the iframe before requesting playback.
  if (player) {
    if (playerReady) player[video.play ? 'loadVideoById' : 'cueVideoById']({ videoId: video.id, startSeconds: video.start });
    return;
  }
  player = new YT.Player('player', {
    videoId: video.id,
    playerVars: {
      autoplay: video.play ? 1 : 0, start: video.start, controls: 1, playsinline: 1,
      cc_load_policy: 1, cc_lang_pref: 'zh-Hant',
      origin: location.origin, widget_referrer: location.origin + '/',
      rel: 0
    },
    events: {
      onReady(event) { playerReady = true;
        clearTimeout(loadingTimer);
        notice('播放器已就緒，按影片中央的播放鍵。字幕可用 CC／齒輪選單調整。');
        diagnostic({ event: 'ready', id: selectedId });
        if (pending && (pending.id !== video.id || pending.start !== video.start || !!pending.play !== !!video.play))
          event.target[pending.play ? 'loadVideoById' : 'cueVideoById']({ videoId: pending.id, startSeconds: pending.start });
      },
      onStateChange(event) {
        clearTimeout(loadingTimer);
        diagnostic({ event: 'state', state: event.data, time: Math.round(event.target.getCurrentTime() || 0) });
        if (event.data === 1) notice('正在播放 · 字幕與語言請用播放器的 CC／齒輪選單。');
        else if (event.data === 2) notice('已暫停 · 按影片內播放鍵繼續。');
        else if (event.data === 0) notice('影片播放完畢。');
        else if (event.data === 3) notice('影片緩衝中…');
      },
      onError(event) {
        clearTimeout(loadingTimer);
        notice(errors[event.data] || '影片載入失敗，請在 YouTube 開啟。', true);
        diagnostic({ event: 'error', code: event.data, id: selectedId });
      },
      onApiChange(event) {
        try {
          const tracks = event.target.getOption('captions', 'tracklist');
          diagnostic({ event: 'captions', tracks: tracks || [] });
        } catch { /* Some videos expose no caption module. */ }
      },
      onAutoplayBlocked() {
        notice('請按影片中央的播放鍵開始播放。');
        diagnostic({ event: 'autoplay-blocked' });
      }
    }
  });
}
let apiRequested = false;
function ensureApi() {
  if (apiRequested) return;
  apiRequested = true;
  const script = document.createElement('script');
  script.src = 'https://www.youtube.com/iframe_api';
  script.onerror = () => {
    apiRequested = false; script.remove();
    notice('無法連線 YouTube，請確認網路後重新載入影片。', true);
    diagnostic({ event: 'api-network-error' });
  };
  document.head.appendChild(script);
}
window.onYouTubeIframeAPIReady = () => {
  apiReady = true;
  if (pending) loadVideo(pending);
};
window.chrome.webview.addEventListener('message', event => {
  const message = event.data;
  switch (message.type) {
    case 'settings':
      $('pin').classList.toggle('active', message.pinned);
      $('pin').setAttribute('aria-pressed', String(message.pinned));
      $('pin').textContent = message.pinned ? '● 保持置頂' : '○ 置頂已關';
      $('opacity').value = message.opacity;
      $('opacity-value').value = message.opacity + '%';
      document.body.classList.toggle('collapsed', message.collapsed);
      document.body.classList.toggle('fullscreen-player', !!message.fullscreen);
      publishFillState();
      requestAnimationFrame(logFillLayout);
      $('collapse').textContent = message.collapsed ? '+' : '⌃';
      $('collapse').title = message.collapsed ? '展開播放器' : '收合並暫停';
      $('collapse').setAttribute('aria-label', $('collapse').title);
      document.querySelectorAll('[data-dock]').forEach(button => {
        button.classList.toggle('active', button.dataset.dock === message.dock);
        button.setAttribute('aria-pressed', String(button.dataset.dock === message.dock));
      });
      break;
    case 'leave-browser-fullscreen':
      if (document.fullscreenElement) document.exitFullscreen().catch(() => {});
      break;
    case 'video': $('url').value = `https://www.youtube.com/watch?v=${message.id}&t=${message.start}`; loadVideo(message); break;
    case 'notice': notice(message.text, !!message.error); break;
    case 'pause': if (player?.pauseVideo) player.pauseVideo(); break;
  }
});
$('load-form').addEventListener('submit', event => { event.preventDefault(); host({ type: 'load', url: $('url').value }); });
$('sample').addEventListener('click', () => {
  $('url').value = 'https://www.youtube.com/watch?v=M7lc1UVf-VE';
  host({ type: 'load', url: $('url').value });
});
$('opacity').addEventListener('input', () => {
  $('opacity-value').value = $('opacity').value + '%';
  host({ type: 'opacity', value: Number($('opacity').value) });
});
for (const type of ['pin', 'collapse', 'close', 'minimize', 'external', 'fill'])
  $(type).addEventListener('click', () => host({ type }));
document.querySelectorAll('[data-dock]').forEach(button => button.addEventListener('click', () => host({ type: 'dock', value: button.dataset.dock })));
let dragging = false, dragX = 0, dragY = 0;
$('drag').addEventListener('pointerdown', event => {
  if (event.button !== 0) return;
  event.preventDefault();
  dragging = true; dragX = event.screenX; dragY = event.screenY;
  $('drag').setPointerCapture(event.pointerId);
  host({ type: 'drag-start' });
});
function sendDragPosition(event) {
  host({ type: 'drag-move', dx: Math.round((event.screenX - dragX) * devicePixelRatio), dy: Math.round((event.screenY - dragY) * devicePixelRatio) });
}
$('drag').addEventListener('pointermove', event => { if (dragging) sendDragPosition(event); });
function finishDrag(event) {
  if (!dragging) return;
  if (event.type === "pointerup") sendDragPosition(event); dragging = false;
  host({ type: 'drag-end' });
}
$('drag').addEventListener('pointerup', finishDrag);
$('drag').addEventListener('pointercancel', finishDrag);
$('drag').addEventListener('lostpointercapture', finishDrag);

document.addEventListener('keydown', event => {
  if (event.key === 'Escape' && document.body.classList.contains('fullscreen-player')) {
    event.preventDefault(); host({ type: 'restore' });
  }
  if (event.ctrlKey && event.key.toLowerCase() === 'l') { event.preventDefault(); $('url').focus(); $('url').select(); }
  if (event.ctrlKey && event.key.toLowerCase() === 't') { event.preventDefault(); host({ type: 'pin' }); }
  if (event.ctrlKey && event.key.toLowerCase() === 'j') { event.preventDefault(); host({ type: 'collapse' }); }
});
host({ type: 'ready' });



for (const handle of document.querySelectorAll('.resize-handle')) {
  let active = false, startX = 0, startY = 0;
  function move(event) {
    host({ type: 'resize-move', dx: Math.round((event.screenX - startX) * devicePixelRatio), dy: Math.round((event.screenY - startY) * devicePixelRatio) });
  }
  handle.addEventListener('pointerdown', event => {
    if (event.button !== 0) return;
    event.preventDefault(); active = true; startX = event.screenX; startY = event.screenY;
    handle.setPointerCapture(event.pointerId);
    host({ type: 'resize-start', edge: handle.dataset.edge });
  });
  handle.addEventListener('pointermove', event => { if (active) move(event); });
  function end(event) {
    if (!active) return;
    if (event.type === 'pointerup') move(event);
    active = false; host({ type: 'resize-end' });
  }
  handle.addEventListener('pointerup', end);
  handle.addEventListener('pointercancel', end);
  handle.addEventListener('lostpointercapture', end);
}


// Verify the regular iframe fills the host without a browser-fullscreen surface.
function logFillLayout() {
  const frame = document.querySelector('#player');
  const rect = frame?.getBoundingClientRect();
  diagnostic({ event: 'window-fill-layout', active: document.body.classList.contains('fullscreen-player'),
    browserFullscreen: !!document.fullscreenElement,
    viewport: [innerWidth, innerHeight],
    frame: rect ? [Math.round(rect.width), Math.round(rect.height)] : null });
}
document.addEventListener('fullscreenchange', () => requestAnimationFrame(logFillLayout));

function publishFillState() {
  document.querySelector('#player')?.contentWindow?.postMessage({
    type: 'floatube-fill-active',
    active: document.body.classList.contains('fullscreen-player')
  }, 'https://www.youtube.com');
}
// Only mirror the displayed CC from this exact YouTube iframe. No transcript is stored.
window.addEventListener('message', event => {
  if (event.origin !== 'https://www.youtube.com' ||
      event.source !== document.querySelector('#player')?.contentWindow) return;
  if (event.data?.type === 'floatube-cc-ready') { publishFillState(); return; }
  if (event.data?.type !== 'floatube-cc') return;
  const data = event.data, overlay = $('cc-overlay');
  if (typeof data.text !== 'string') return;
  overlay.textContent = data.text.slice(0, 2000);
  overlay.hidden = !data.text.trim();
  overlay.style.bottom = Math.max(12, Math.min(innerHeight / 2, Number(data.bottom) || 14)) + 'px';
  overlay.style.fontSize = Math.max(13, Math.min(28, Number(data.fontSize) || 14)) + 'px';
});
