// Runs only inside the embedded YouTube player. Text stays in this local view;
// it follows YouTube's active CC track and is never sent to the native log.
(() => {
  if (location.hostname !== 'www.youtube.com' || !location.pathname.startsWith('/embed/')) return;
  let scheduled = false, last = '';
  const style = document.createElement('style');
  style.textContent = 'html.floatube-host-captions .ytp-caption-window-container{opacity:0!important}';
  addEventListener('message', event => {
    if (event.origin === 'https://local.floatube' && event.source === parent &&
        event.data?.type === 'floatube-fill-active') {
      document.documentElement?.classList.toggle('floatube-host-captions', event.data.active === true);
    }
  });

  function publish() {
    scheduled = false;
    const windows = [...document.querySelectorAll('[id^="caption-window-"]')];
    const text = windows.filter(node => {
      const r = node.getBoundingClientRect(), s = getComputedStyle(node);
      return r.width > 0 && r.height > 0 && s.display !== 'none' &&
        s.visibility !== 'hidden' && Number(s.opacity) > 0;
    }).map(node => node.innerText.trim()).filter(Boolean).join('\n');
    const video = document.querySelector('video');
    const r = video?.getBoundingClientRect();
    let inset = 14;
    if (r && r.height > 0) {
      const aspect = video.videoWidth / video.videoHeight;
      const pictureHeight = Number.isFinite(aspect) && aspect > 0 ? Math.min(r.height, r.width / aspect) : r.height;
      inset = Math.max(14, innerHeight - (r.top + (r.height + pictureHeight) / 2) + 10);
    }
    const font = windows[0] ? parseFloat(getComputedStyle(windows[0]).fontSize) : 14;
    const value = { type: 'floatube-cc', text: text.slice(0, 2000),
      bottom: Math.round(inset), fontSize: Math.max(13, Math.min(28, font || 14)) };
    const signature = JSON.stringify(value);
    if (signature === last) return;
    last = signature;
    parent.postMessage(value, 'https://local.floatube');
  }
  function schedule() {
    if (!scheduled) { scheduled = true; requestAnimationFrame(publish); }
  }
  function observe() {
    document.documentElement.appendChild(style);
    parent.postMessage({type:'floatube-cc-ready'}, 'https://local.floatube');
    new MutationObserver(schedule).observe(document.documentElement,
      { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ['class', 'style'] });
    addEventListener('resize', schedule);
    // Also catches media geometry changes without a DOM mutation.
    setInterval(schedule, 500);
    schedule();
  }
  if (document.readyState === 'loading') addEventListener('DOMContentLoaded', observe, { once: true });
  else observe();
})();
