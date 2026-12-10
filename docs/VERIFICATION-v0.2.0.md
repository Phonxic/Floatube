# Floatube v0.2.0 攜帶版驗證

驗證日期：2026-12-10。

## 環境與內附元件

- 測試：Windows 11 x64，OS build 22631。
- .NET / Windows Desktop Runtime：10.0.16，self-contained。
- WebView2 Fixed Version Runtime：158.0.4370.61，x64。
- WebView2 來自 Microsoft 官方 CAB，msedgewebview2.exe 的 Microsoft Corporation 簽章有效。

## 已完成

- ZIP 完整性／CRC 通過，解壓至不同於建置輸出的新路徑。
- ZIP 不含 Data、快取、settings.json、本機 log 或開發進度筆記。
- 39/39 自我檢查通過。
- 將 DOTNET_ROOT 與 DOTNET_ROOT_X64 指向不存在的資料夾後，仍可執行自包含版本。
- 程式實測確認 System.Private.CoreLib.dll 來自解壓後的程式資料夾。
- WebView2 實際程序路徑位於內附 WebView2Runtime，而非系統安裝版。
- 真實 YouTube 範例播放成功，字幕可見。
- 填滿浮動小視窗後，字幕仍可見，視窗位置與尺寸不變。
- 圖示、置頂、不透明度、四方向停靠、收合／展開、字幕訊息來源限制等受影響檢查通過。

## 驗證範圍

本機測試證明此版使用內附執行環境；未移除系統執行環境，也未在另一台實體電腦或使用者家中電腦測試。Windows 10 已依 Microsoft 文件加入固定版 Runtime 的資料夾權限處理，但尚未在 Windows 10 實機測試。

影片播放仍需要網路，且受 YouTube 是否允許嵌入、影片可用性及字幕提供情況影響。
