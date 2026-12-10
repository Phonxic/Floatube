# Floatube

<img src="src/Floatube/Assets/floatube.png" width="112" alt="Floatube icon">

Windows 浮動 YouTube 播放器，讓影片留在桌面一角。

## 下載使用

到 [GitHub Releases](https://github.com/Phonxic/Floatube/releases/latest) 下載 **win-x64-portable.zip**，完整解壓到電腦上的可寫入資料夾，再雙擊 **Floatube.exe**。

攜帶版已包含 .NET Desktop Runtime 與 Microsoft WebView2 Fixed Version Runtime，不需要另外安裝這兩套執行環境。播放 YouTube 仍需要網路。

目標平台：Windows x64。已測試的平台與內附執行環境版本，請看該版 Release 說明。請先將檔案複製至家中電腦並解壓，不能直接在 ZIP 內執行。

## 功能

- 視窗置頂、拖曳移動與邊緣縮放。
- 不透明度 35%～100%。
- 左側、右側、頂端、底部停靠。
- 收合／展開；收合與最小化會暫停影片。
- 填滿浮動小視窗，視窗大小與位置保持不變。
- YouTube CC 字幕；填滿模式同步顯示目前選用的字幕，跟隨 CC 開關。
- 保留視窗設定；資料存放於程式旁的 `Data/`。

填滿：點標題列的 ⛶ 或播放器全螢幕按鈕。退出：按 Esc 或右上角「↙ 還原」。

字幕語言與可用性取決於 YouTube 影片。私人、地區／年齡限制或禁止嵌入的影片可能無法播放，可在 YouTube 開啟。

## 從原始碼編譯

需要 .NET 10 SDK。一般版本：

```powershell
.\build.ps1
```

自帶 .NET 與 WebView2 的攜帶版：

```powershell
.\build-portable.ps1
```

編譯腳本會從 NuGet 與 Microsoft 官方下載對應執行環境。請在本機可寫入的資料夾執行。產物位於 `app/` 或 `releases/`。

## 執行環境與資料

攜帶版會明確載入內附 `WebView2Runtime/`；沒有使用系統安裝版作為攜帶版的替代品。請保留所有檔案與資料夾。

`Data/` 不隨發行版提供；首次執行會建立。刪除攜帶版資料夾即移除程式與其中的本機資料。原始碼及發行檔均不包含開發者的快取、個人設定與使用紀錄。

內附的固定版 WebView2 不會自動更新，會隨 Floatube 新版本更換。Microsoft 元件的授權與第三方告知文件隨執行環境保留，另見 [第三方元件說明](THIRD-PARTY-NOTICES.md)。

本工具使用 YouTube 官方嵌入播放器，與 YouTube／Google 無隸屬關係。
