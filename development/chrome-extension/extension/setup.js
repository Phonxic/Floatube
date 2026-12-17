const status = document.getElementById('status');
const error = new URLSearchParams(location.search).get('error');
if (error) status.textContent = '連接尚未完成：' + error + '\n請依下方步驟安裝連接，然後再試一次。';
document.getElementById('check').addEventListener('click', async () => {
  status.textContent = '正在檢查…';
  try {
    const result = await chrome.runtime.sendNativeMessage('com.floatube.player', {action: 'ping'});
    if (!result?.ok) throw new Error(result?.error || '沒有收到回應。');
    status.textContent = `連接成功！Floatube ${result.version} 已就緒。`;
  } catch (e) { status.textContent = '連接失敗：' + e.message + '\n請執行「安裝連接.cmd」，並確認程式資料夾沒有搬移。'; }
});
