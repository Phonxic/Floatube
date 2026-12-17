export function videoUrl(input, seconds) {
  let url;
  try { url = new URL(input); } catch { return null; }
  if (!['https:', 'http:'].includes(url.protocol) || url.port || url.username || url.password) return null;
  if (!['youtube.com', 'www.youtube.com', 'm.youtube.com', 'music.youtube.com', 'youtu.be', 'www.youtu.be'].includes(url.hostname)) return null;
  const parts = url.pathname.split('/').filter(Boolean);
  const id = url.hostname.endsWith('youtu.be') ? (parts.length === 1 ? parts[0] : null)
    : parts.length === 1 && parts[0] === 'watch' ? url.searchParams.get('v')
    : parts.length === 2 && ['shorts', 'live', 'embed'].includes(parts[0]) ? parts[1] : null;
  if (!id || !/^[a-zA-Z0-9_-]{11}$/.test(id)) return null;
  if (!Number.isFinite(seconds)) {
    const text = url.searchParams.get('t') ?? url.searchParams.get('start') ?? url.hash.replace(/^#t=/, '') ?? '0';
    seconds = /^\d+$/.test(text) ? Number(text) : /^(?=\d)(?:\d+h)?(?:\d+m)?(?:\d+s)?$/.test(text)
      ? [...text.matchAll(/(\d+)([hms])/g)].reduce((sum, match) => sum + Number(match[1]) * ({h:3600,m:60,s:1}[match[2]]), 0) : 0;
  }
  const start = Math.min(604800, Math.max(0, Math.floor(seconds)));
  return `https://www.youtube.com/watch?v=${id}&t=${start}`;
}

// Runs only after the user clicks the toolbar icon (activeTab).
export function readVideo() {
  const video = document.querySelector('video');
  return {url: location.href, seconds: video && Number.isFinite(video.currentTime) ? video.currentTime : null,
    play: !!video && !video.paused && !video.ended};
}

export function pauseVideo(expectedUrl) {
  if (location.href !== expectedUrl) return;
  document.querySelector('video')?.pause();
}
