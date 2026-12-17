# Floatube

<img src="development/src/Floatube/Assets/floatube.png" width="96" alt="Floatube icon">

Windows 浮動 YouTube 播放器，支援置頂、透明度、字幕及 Chrome 一鍵開啟。

## 下載

請到 [最新發行版](https://github.com/Phonxic/Floatube/releases/latest) 下載：

| 檔案 | 使用方式 |
| --- | --- |
| `Floatube-v0.3.4-win-x64-Setup.exe` | 一般使用：執行安裝精靈，可選擇位置並建立桌面／開始功能表捷徑。 |
| `Floatube-v0.3.4-win-x64-portable.zip` | 攜帶使用：完整解壓，雙擊第一層的 `Floatube.exe`。 |

兩者都包含 .NET 10.0.16 與 WebView2 158.0.4370.61 執行環境，播放 YouTube 需要網路。
安裝版預設放 D:/Apps/Floatube；沒有 D 槽時放目前使用者的 LocalAppData/Programs/Floatube，也可自行選位置。
本專案目前的發行檔尚未數位簽章；SHA256 校驗檔附在 Release。

## 功能

- 視窗置頂，透明度 35%～100%，拖曳移動及邊緣縮放。
- 左、右、頂、底停靠；收合及最小化會暫停影片。
- 填滿浮動小視窗，保留同一個影片 iframe 與 CC 字幕。
- 填滿時，還原／收合／最小化／關閉工具列凸出在影片外側上緣，避免遮住 YouTube 按鈕；頂部空間不足會尋找其他外側位置。
- 收合後展開回填滿模式。
- Chrome 工具列一鍵傳入影片、目前時間及播放狀態；優先重用已執行視窗，未執行時才開新視窗。

YouTube 登入狀態及字幕語言設定與 Chrome 分開。部分影片禁止嵌入；自動播放也可能需要在播放器補按播放鍵。
內附 WebView2 固定版會隨 Floatube 發行更新。

## Chrome 擴充功能

1. 安裝版可在精靈中勾選 Chrome 連接設定；攜帶版先執行 `Chrome擴充功能/安裝連接.cmd`。
2. Chrome 開啟 `chrome://extensions`，開啟開發人員模式。
3. 按「載入未封裝項目」，選擇程式資料夾內的 `Chrome擴充功能/extension`。
4. 固定工具列圖示，開啟 YouTube 影片後點 Floatube。

已載入相同擴充功能的電腦可以沿用原圖示。擴充功能尚未上架 Chrome 商店。
權限為 activeTab、scripting、nativeMessaging；僅在點擊時讀取目前分頁及播放時間，沒有所有網站的永久存取權，也不蒐集／上傳瀏覽紀錄。

## 解除安裝

安裝版可從開始功能表的「Floatube → 解除安裝 Floatube」移除，個人設定與快取會保留在程式檔案/Data。
攜帶版先執行「移除連接.cmd」，關閉播放器後刪除解壓資料夾。
Chrome 擴充功能需另外從 `chrome://extensions` 移除。

## 原始碼與建置

- `development/src/Floatube`：WinForms、WebView2、播放器與字幕介面。
- `development/src/Launcher`：攜帶版第一層的原生啟動器。
- `development/chrome-extension`：Chrome MV3 及目前使用者層級連接工具。
- `development/installer`：Inno Setup 安裝腳本及繁中資源。
- `development/tools`：建置腳本；`development/tests`：測試。
- `releases`、`development/builds/cache/verification/archives`：本機產物，不納入 Git。

需要 .NET 10 SDK；原生啟動器另需 Visual Studio C++ 建置工具及 Windows SDK；安裝檔另需 Inno Setup 6.7.4 或相容版本。

```powershell
# 一般版本（使用系統 .NET／WebView2）
.\development\tools\build.ps1
# 自帶執行環境的攜帶版
.\development\tools\build-portable.ps1
# 安裝版，來源為剛產生的攜帶版 ZIP
.\development\tools\build-installer.ps1 -Compiler 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe'
```

一般版本的自我檢查：`app/Floatube.exe --self-test`；攜帶版可用第一層 `Floatube.exe --self-test`。
檢查報告寫入程式旁的 Data/self-test.json；`--self-test-fill-close` 另檢查填滿控制列關閉鍵。
Node.js 邏輯檢查：`node development/tests/chrome/test-chrome.mjs`。
視窗重用整合測試需先關閉其他 Floatube，安裝測試需使用沒有既有安裝的獨立測試帳號。

v0.3.4 將原工作目錄移除後保留的修改腳本、已安裝資產及先前公開來源重新整理，重新建置發行檔。
`portable-runtime.json` 記錄本次來源指紋；來源目錄保留原始位元組，方便核對發行檔與 Git 來源。驗證結果見 Release 說明。
第三方告知文件見 [THIRD-PARTY-NOTICES](development/docs/THIRD-PARTY-NOTICES.md)。
