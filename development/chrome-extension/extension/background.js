import {videoUrl, readVideo, pauseVideo} from './core.mjs';

const busy = new Set();
chrome.action.onClicked.addListener(async tab => {
  if (!tab.id || busy.has(tab.id)) return;
  busy.add(tab.id);
  try {
    if (!videoUrl(tab.url)) throw new Error('請先開啟一部 YouTube 影片，再點 Floatube 圖示。');
    await chrome.action.setBadgeText({tabId: tab.id, text: '…'});
    let state = {url: tab.url, seconds: null, play: false};
    try {
      const results = await chrome.scripting.executeScript({target: {tabId: tab.id}, func: readVideo});
      state = results[0]?.result ?? state;
    } catch { /* Redirected short links can still open at the URL timestamp. */ }
    const url = videoUrl(state.url, state.seconds);
    if (!url) throw new Error('目前頁面不是有效的 YouTube 影片。');
    const response = await chrome.runtime.sendNativeMessage('com.floatube.player', {action: 'open', url, play: state.play});
    if (!response?.ok) throw new Error(response?.error || 'Floatube 沒有回應。');
    if (state.play) {
      await chrome.scripting.executeScript({target: {tabId: tab.id}, func: pauseVideo, args: [state.url]}).catch(() => {});
    }
    await chrome.action.setBadgeBackgroundColor({tabId: tab.id, color: '#47c8ae'});
    await chrome.action.setBadgeText({tabId: tab.id, text: '✓'});
    await chrome.action.setTitle({tabId: tab.id, title: '已交給 Floatube；若未自動播放，請按小視窗的播放鍵。'});
  } catch (error) {
    await chrome.action.setBadgeBackgroundColor({tabId: tab.id, color: '#cc514b'});
    await chrome.action.setBadgeText({tabId: tab.id, text: '!'});
    const message = String(error.message || error);
    await chrome.tabs.create({url: chrome.runtime.getURL('setup.html') + '?error=' + encodeURIComponent(message)});
  } finally { busy.delete(tab.id); }
});
